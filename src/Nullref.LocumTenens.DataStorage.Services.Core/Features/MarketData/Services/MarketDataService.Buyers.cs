using Nullref.Common.ModelBases.Exceptions;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketData.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketData.Utilities;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketData.Services;

public partial class MarketDataService
{
    private const string BuyerCaveat =
        "Hospital figures are each hospital's latest CMS cost report (fiscal years differ, so a state's total is a rough guide); a blank contract-labor line is read as none claimed. "
        + "Nursing-home figures are direct-care hours from CMS Payroll-Based Journal. No hospital or nursing home is named on this page.";

    public async Task<StateBuyersModel> GetStateBuyers(StateBuyersQueryModel query)
    {
        var state = await RequireState(query.State, nameof(query.State));

        var hospitals = await _context.HospitalContractLabor.AsNoTracking()
            .Where(x => x.StateId == state.Id)
            .Select(x => new { x.RuralUrban, x.ContractLaborDirectCare, x.TotalSalaries })
            .ToListAsync();

        var withSalaries = hospitals.Where(x => x.TotalSalaries is > 0).ToList();
        var enough = withSalaries.Count >= MinimumReports;

        decimal? Share(IEnumerable<decimal?> contract, IEnumerable<decimal?> salaries)
        {
            var s = salaries.Sum(x => x ?? 0m);
            return s > 0 ? contract.Sum(x => x ?? 0m) / s : null;
        }

        var contractTotal = withSalaries.Sum(x => x.ContractLaborDirectCare ?? 0m);
        var salaryTotal = withSalaries.Sum(x => x.TotalSalaries ?? 0m);

        var bands = new int[BuyerStatistics.HospitalBandLabels.Length];
        foreach (var h in withSalaries)
            bands[BuyerStatistics.HospitalBand(BuyerStatistics.HospitalShare(h.ContractLaborDirectCare, h.TotalSalaries)!.Value)]++;

        var settings = new List<HospitalSplitModel>();
        foreach (var setting in new[] { "Rural", "Urban" })
        {
            var group = withSalaries.Where(x => x.RuralUrban == setting).ToList();
            var groupEnough = group.Count >= MinimumReports;
            settings.Add(new HospitalSplitModel
            {
                Setting = setting,
                Hospitals = group.Count,
                ContractLabor = groupEnough ? group.Sum(x => x.ContractLaborDirectCare ?? 0m) : null,
                Salaries = groupEnough ? group.Sum(x => x.TotalSalaries ?? 0m) : null,
                Share = groupEnough ? Share(group.Select(x => x.ContractLaborDirectCare), group.Select(x => x.TotalSalaries)) : null,
            });
        }

        var national = await _context.HospitalContractLabor.AsNoTracking().Where(x => x.TotalSalaries > 0)
            .GroupBy(x => 1)
            .Select(g => new { Contract = g.Sum(x => x.ContractLaborDirectCare ?? 0m), Salaries = g.Sum(x => x.TotalSalaries ?? 0m) })
            .FirstOrDefaultAsync();

        // Nursing homes: the quarterly trend from the state totals, the histogram from the homes in the latest quarter.
        var trendRows = await _context.NursingHomeStaffingState.AsNoTracking().OrderBy(x => x.Quarter).ToListAsync();
        var trend = trendRows.GroupBy(x => x.Quarter).Select(g =>
        {
            var own = g.FirstOrDefault(x => x.StateId == state.Id);
            var allHours = g.Sum(x => x.RnHours + x.LpnHours + x.CnaHours);
            return new AgencyTrendPointModel
            {
                Quarter = g.Key,
                StateShare = own is null ? null : BuyerStatistics.AgencyShare(own.RnHours + own.LpnHours + own.CnaHours, own.RnContractHours + own.LpnContractHours + own.CnaContractHours),
                NationalShare = BuyerStatistics.AgencyShare(allHours, g.Sum(x => x.RnContractHours + x.LpnContractHours + x.CnaContractHours)),
            };
        }).OrderBy(x => x.Quarter).ToList();

        var latest = trend.Count == 0 ? null : trend[^1].Quarter;
        var homeShares = latest is null
            ? []
            : (await _context.NursingHomeStaffing.AsNoTracking()
                    .Where(x => x.StateId == state.Id && x.Quarter == latest)
                    .Select(x => new { Total = x.RnHours + x.LpnHours + x.CnaHours, Contract = x.RnContractHours + x.LpnContractHours + x.CnaContractHours })
                    .ToListAsync())
                .Select(x => BuyerStatistics.AgencyShare(x.Total, x.Contract))
                .Where(x => x is not null)
                .Select(x => x!.Value)
                .ToList();
        var homeBands = new int[BuyerStatistics.AgencyBandLabels.Length];
        foreach (var share in homeShares) homeBands[BuyerStatistics.AgencyBand(share)]++;

        return new StateBuyersModel
        {
            StateSlug = state.Slug,
            StateName = state.Name,
            Hospitals = new HospitalBuyersModel
            {
                HospitalCount = hospitals.Count,
                WithSalariesCount = withSalaries.Count,
                ClaimedContractLaborCount = withSalaries.Count(x => x.ContractLaborDirectCare is > 0),
                TotalContractLabor = withSalaries.Count == 0 ? null : contractTotal,
                TotalSalaries = withSalaries.Count == 0 ? null : salaryTotal,
                ContractLaborShare = enough ? BuyerStatistics.HospitalShare(contractTotal, salaryTotal) : null,
                NationalShare = national is null ? null : BuyerStatistics.HospitalShare(national.Contract, national.Salaries),
                Bands = enough
                    ? BuyerStatistics.HospitalBandLabels.Select((label, i) => new CountBandModel { Label = label, Count = bands[i] }).ToList()
                    : [],
                Settings = settings,
            },
            NursingHomes = new NursingHomeBuyersModel
            {
                LatestQuarter = latest,
                HomeCount = homeShares.Count,
                Trend = trend,
                Bands = homeShares.Count >= MinimumReports
                    ? BuyerStatistics.AgencyBandLabels.Select((label, i) => new CountBandModel { Label = label, Count = homeBands[i] }).ToList()
                    : [],
            },
            Sources = await ReadSources(CostReportKey, PbjKey),
            Caveat = BuyerCaveat,
        };
    }

    /// <summary>The state a query names, by slug or abbreviation; 422 when it names none or an unavailable one.</summary>
    private async Task<DbEntity.State> RequireState(string? term, string field)
    {
        if (string.IsNullOrWhiteSpace(term))
            throw new RequestValidationException(field, "Name a state.");
        var t = term.Trim();
        return await _context.State.AsNoTracking()
                   .FirstOrDefaultAsync(x => x.IsJobLocation && (x.Slug == t.ToLower() || x.Abbr == t.ToUpper()))
               ?? throw new RequestValidationException(field, "That state is not available.");
    }
}
