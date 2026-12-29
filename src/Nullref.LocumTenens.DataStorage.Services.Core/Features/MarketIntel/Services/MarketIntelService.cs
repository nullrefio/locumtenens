using Microsoft.Extensions.Logging;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketData.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketData.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketData.Utilities;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketIntel.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketIntel.Utilities;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.NpiData.Services;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketIntel.Services;

public interface IMarketIntelService
{
    /// <summary>
    /// The supply brief for a specialty (and optionally a state), read from the last stored snapshot.
    /// Never calls the registry. A specialty with no registry pairing, or one not refreshed yet,
    /// comes back with <c>Available = false</c> and a note, not an error.
    /// </summary>
    [QueryMethod]
    Task<MarketBriefModel> GetBrief(MarketBriefQueryModel query);

    /// <summary>
    /// The largest employers of a specialty in a state, from the registry. Site admins only. A
    /// registry outage returns an empty list.
    /// </summary>
    [QueryMethod]
    Task<ListItemsModel<MarketTargetModel>> GetTargets(MarketTargetsQueryModel query);

    /// <summary>
    /// The state's hospitals ranked by contract-labor dollars and its nursing homes by agency share, with the registry's
    /// employers lined up against the hospitals by normalised name, city and state. Site admins only.
    /// </summary>
    [QueryMethod]
    Task<BuyerTargetsModel> GetBuyerTargets(BuyerTargetsQueryModel query);

    /// <summary>
    /// Refreshes up to <paramref name="max"/> stored briefs, most demanded first: the specialty/state
    /// pairs with the most open postings that have a registry pairing, then any stored brief older
    /// than <paramref name="staleAfter"/>. Called by the background job, not an API surface.
    /// Returns the number of briefs the registry answered.
    /// </summary>
    Task<int> RefreshBriefs(int max, TimeSpan staleAfter);
}

/// <summary>
/// Joins the NPI registry's supply figures to this site's own open postings. Pages read
/// <c>NpiMarketSnapshot</c> rows and never wait on the registry: a state brief takes about 17
/// seconds upstream, so the refresh runs in the background (<see cref="RefreshBriefs"/>).
/// </summary>
[ScopedLifetime]
public class MarketIntelService : ServiceBase, IMarketIntelService
{
    private const string SourceText = "NPI registry via npidata.cc";

    private readonly INpiDataGateway _gateway;

    public MarketIntelService(IServiceConfiguration serviceConfiguration, INpiDataGateway gateway)
        : base(serviceConfiguration)
    {
        _gateway = gateway.ThrowIfArgumentNull();
    }

    public async Task<MarketBriefModel> GetBrief(MarketBriefQueryModel query)
    {
        query.Validate();

        var specialty = await _context.Specialty.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Slug == query.SpecialtySlug)
            .ThrowIfNotFoundAsync(nameof(_context.Specialty));

        var state = NormalizeState(query.State);
        var openJobs = await CountOpenJobs(specialty.Id, state);

        var model = new MarketBriefModel
        {
            SpecialtySlug = specialty.Slug,
            SpecialtyName = specialty.Name,
            State = state.Length == 0 ? null : state,
            OpenJobs = openJobs,
            Source = SourceText,
        };

        var registrySlug = NpiSpecialtyMap.RegistrySlugFor(specialty.Slug);
        if (registrySlug is null)
        {
            model.Note = "No matching specialty in the NPI registry, so there is no supply figure for this one.";
            return model;
        }

        var snapshot = await _context.NpiMarketSnapshot.AsNoTracking()
            .FirstOrDefaultAsync(x => x.RegistrySlug == registrySlug && x.State == state);
        var payload = snapshot is null ? null : BriefPayload.FromJson(snapshot.Payload);
        if (snapshot is null || payload is null)
        {
            model.Note = "The registry figures for this market have not been loaded yet.";
            return model;
        }

        model.Available = true;
        model.ProviderCount = payload.ProviderCount;
        model.Per100k = Round(payload.Per100k);
        model.StatePer100k = Round(payload.StatePer100k);
        model.NationalPer100k = Round(payload.NationalPer100k);
        model.RetirementExposure = Round(payload.RetirementExposure);
        model.KnownGraduationShare = Round(payload.KnownGraduationShare);
        model.NewNpiLast90Days = payload.NewNpiLast90Days;
        model.NewNpiLast12Months = payload.NewNpiLast12Months;
        model.RefreshedTimestamp = snapshot.RefreshedAt.ToLocalDateTime();
        model.Source = payload.Source ?? SourceText;
        if (payload.KnownGraduationShare is < 0.5)
        {
            model.Note = "Fewer than half of these providers list a graduation year, so the retirement figure is a rough guide.";
        }

        return model;
    }

    public async Task<ListItemsModel<MarketTargetModel>> GetTargets(MarketTargetsQueryModel query)
    {
        query.Validate();
        await GetCallerSiteAdmin();

        var specialty = await _context.Specialty.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Slug == query.SpecialtySlug)
            .ThrowIfNotFoundAsync(nameof(_context.Specialty));

        var registrySlug = NpiSpecialtyMap.RegistrySlugFor(specialty.Slug);
        var state = NormalizeState(query.State);
        if (registrySlug is null || state.Length == 0)
        {
            return new ListItemsModel<MarketTargetModel> { Items = [] };
        }

        var employers = await _gateway.GetEmployers(registrySlug, state, query.Count);
        return new ListItemsModel<MarketTargetModel>
        {
            Items = (employers ?? []).Select(x => new MarketTargetModel
            {
                Npi = x.Npi,
                Name = x.Name,
                City = x.City,
                State = x.State,
                ClinicianCount = x.ClinicianCount,
            }).ToList(),
        };
    }

    /// <summary>A nursing home needs this many resident-days in the quarter to be ranked by agency share.</summary>
    internal const int MinimumResidentDays = 1000;

    public async Task<BuyerTargetsModel> GetBuyerTargets(BuyerTargetsQueryModel query)
    {
        query.Validate();
        await GetCallerSiteAdmin();

        var term = query.State.Trim();
        var state = await _context.State.AsNoTracking()
            .FirstOrDefaultAsync(x => x.IsJobLocation && (x.Slug == term.ToLower() || x.Abbr == term.ToUpper()))
            ?? throw new RequestValidationException(nameof(query.State), "That state is not available.");

        // The registry's employers first, so the hospital list can be lined up against them.
        IReadOnlyList<MarketTargetModel> employers = [];
        var registryAvailable = false;
        var registrySlug = string.IsNullOrWhiteSpace(query.SpecialtySlug) ? null : NpiSpecialtyMap.RegistrySlugFor(query.SpecialtySlug.Trim());
        if (registrySlug is not null)
        {
            var found = await _gateway.GetEmployers(registrySlug, state.Abbr, BuyerTargetsQueryModel.MaxCount);
            if (found is not null)
            {
                registryAvailable = true;
                employers = found.Select(x => new MarketTargetModel
                {
                    Npi = x.Npi, Name = x.Name, City = x.City, State = x.State, ClinicianCount = x.ClinicianCount,
                }).ToList();
            }
        }

        var hospitals = await _context.HospitalContractLabor.AsNoTracking().Where(x => x.StateId == state.Id).ToListAsync();
        var employerByKey = new Dictionary<string, MarketTargetModel>(StringComparer.Ordinal);
        foreach (var e in employers)
            employerByKey.TryAdd(BuyerStatistics.MatchKey(e.Name, e.City, e.State ?? state.Abbr), e);
        var matchedKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var h in hospitals)
        {
            var key = BuyerStatistics.MatchKey(h.Name, h.City, state.Abbr);
            if (employerByKey.ContainsKey(key)) matchedKeys.Add(key);
        }

        var ranked = hospitals
            .OrderByDescending(x => x.ContractLaborDirectCare ?? -1m)
            .ThenBy(x => x.Ccn, StringComparer.Ordinal)
            .Take(query.Count)
            .Select(h =>
            {
                employerByKey.TryGetValue(BuyerStatistics.MatchKey(h.Name, h.City, state.Abbr), out var employer);
                return new BuyerHospitalModel
                {
                    Ccn = h.Ccn,
                    Name = h.Name,
                    City = h.City,
                    ContractLabor = h.ContractLaborDirectCare,
                    ShareOfSalaries = BuyerStatistics.HospitalShare(h.ContractLaborDirectCare, h.TotalSalaries),
                    Beds = h.Beds,
                    IsRural = h.RuralUrban is null ? null : h.RuralUrban == "Rural",
                    // Only where the Medicare payment class disagrees with geography.
                    MedicareRuralClass = h.MedicareRuralClass is not null && h.RuralUrban is not null && h.MedicareRuralClass != h.RuralUrban ? h.MedicareRuralClass : null,
                    MatchedNpi = employer?.Npi,
                    MatchedClinicianCount = employer?.ClinicianCount,
                };
            })
            .ToList();

        var quarter = await _context.NursingHomeStaffing.AsNoTracking().Where(x => x.StateId == state.Id).MaxAsync(x => x.Quarter);
        var homes = quarter is null
            ? []
            : (await _context.NursingHomeStaffing.AsNoTracking().Where(x => x.StateId == state.Id && x.Quarter == quarter && x.ResidentDays >= MinimumResidentDays).ToListAsync())
                .Select(x => new
                {
                    Row = x,
                    Total = x.RnHours + x.LpnHours + x.CnaHours,
                    Contract = x.RnContractHours + x.LpnContractHours + x.CnaContractHours,
                })
                .Where(x => x.Total > 0)
                .ToList();

        var matchedEmployers = employerByKey.Keys.Count(matchedKeys.Contains);
        var unmatched = employers
            .Where(e => !matchedKeys.Contains(BuyerStatistics.MatchKey(e.Name, e.City, e.State ?? state.Abbr)))
            .ToList();

        return new BuyerTargetsModel
        {
            StateAbbr = state.Abbr,
            StateName = state.Name,
            HospitalCount = hospitals.Count,
            Hospitals = ranked,
            NursingHomeQuarter = quarter,
            NursingHomeCount = homes.Count,
            NursingHomes = homes
                .OrderByDescending(x => x.Contract / x.Total)
                .ThenByDescending(x => x.Contract)
                .ThenBy(x => x.Row.ProviderNumber, StringComparer.Ordinal)
                .Take(query.Count)
                .Select(x => new BuyerNursingHomeModel
                {
                    ProviderNumber = x.Row.ProviderNumber,
                    Name = x.Row.Name,
                    City = x.Row.City,
                    AgencyShare = x.Contract / x.Total,
                    ContractHours = x.Contract,
                    TotalHours = x.Total,
                    ResidentDays = x.Row.ResidentDays,
                })
                .ToList(),
            Merge = new BuyerMergeModel
            {
                RegistryAvailable = registryAvailable,
                EmployerCount = employers.Count,
                MatchedEmployerCount = matchedEmployers,
                MatchRate = employers.Count == 0 ? null : Math.Round((decimal)matchedEmployers / employers.Count, 4),
                MatchedRankedHospitalCount = ranked.Count(x => x.MatchedNpi is not null),
                UnmatchedEmployers = unmatched,
            },
            Sources = (await _context.MarketDataSource.AsNoTracking()
                    .Where(x => x.Key == "cms-cost-report" || x.Key == "cms-pbj")
                    .OrderBy(x => x.Name)
                    .ToListAsync())
                .Select(MarketDataService.ToSourceModel)
                .ToList(),
        };
    }

    public async Task<int> RefreshBriefs(int max, TimeSpan staleAfter)
    {
        var now = _dateService.CurrentDate;

        // Demand first: the specialty/state pairs with open postings and a registry pairing.
        var demand = await _context.Job.AsNoTracking()
            .Where(x => x.IsActive && !x.IsDeleted && x.Status == JobStatusConstants.Published)
            .GroupBy(x => new { SpecialtySlug = x.Specialty!.Slug, StateAbbr = x.State!.Abbr })
            .Select(g => new { g.Key.SpecialtySlug, g.Key.StateAbbr, Count = g.Count() })
            .ToListAsync();

        var wanted = demand
            .Select(x => (Registry: NpiSpecialtyMap.RegistrySlugFor(x.SpecialtySlug), State: NormalizeState(x.StateAbbr), x.Count))
            .Where(x => x.Registry is not null && x.State.Length > 0)
            .OrderByDescending(x => x.Count)
            .Select(x => (Registry: x.Registry!, x.State))
            .Distinct()
            .ToList();

        var stored = await _context.NpiMarketSnapshot.ToListAsync();
        var staleBefore = now - staleAfter;

        // Missing first, then oldest; a fresh snapshot is left alone.
        var queue = wanted
            .Select(w => (w.Registry, w.State, Row: stored.FirstOrDefault(s => s.RegistrySlug == w.Registry && s.State == w.State)))
            .Where(x => x.Row is null || x.Row.RefreshedAt <= staleBefore)
            .OrderBy(x => x.Row?.RefreshedAt ?? DateTime.MinValue)
            .Take(Math.Max(0, max))
            .ToList();

        var answered = 0;
        foreach (var item in queue)
        {
            var brief = await _gateway.GetMarketBrief(item.Registry, item.State);
            if (brief is null)
            {
                // A failure (the registry is down, or it 500s on this specialty) leaves the old snapshot in place.
                _logger.LogInformation("NPI market brief not refreshed for {Slug} {State}.", item.Registry, item.State);
                continue;
            }

            var json = BriefPayload.From(brief).ToJson();
            if (item.Row is null)
            {
                _context.NpiMarketSnapshot.Add(new DbEntity.NpiMarketSnapshot
                {
                    RegistrySlug = item.Registry, State = item.State, Payload = json, RefreshedAt = now,
                });
            }
            else
            {
                item.Row.Payload = json;
                item.Row.RefreshedAt = now;
            }

            await _context.SaveChangesAsync();
            answered++;
        }

        return answered;
    }

    private async Task<int> CountOpenJobs(Guid specialtyId, string state)
        => await _context.Job.AsNoTracking()
            .Where(x => x.IsActive && !x.IsDeleted && x.Status == JobStatusConstants.Published && x.SpecialtyId == specialtyId)
            .Where(x => state == "" || x.State!.Abbr == state)
            .CountAsync();

    private static string NormalizeState(string? state) => (state ?? string.Empty).Trim().ToUpperInvariant();

    private static decimal? Round(double? value) => value is null ? null : Math.Round((decimal)value.Value, 4);
}
