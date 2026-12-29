using Nullref.Common.ModelBases.Exceptions;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketData.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketData.Utilities;
using Nullref.LocumTenens.Infrastructure;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketData.Services;

public partial class MarketDataService
{
    public async Task<FacilityMarketModel> GetFacilityMarket()
    {
        // The facility is the caller's own, resolved from the token; nothing in the request can name another.
        var seat = await _context.FacilityUser.AsNoTracking().FirstOrDefaultAsync(x => x.Id == _userContextService.UserId)
            ?? throw new ForbiddenException();
        var facility = await _context.Facility.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == seat.FacilityId)
            .ThrowIfNotFoundAsync(nameof(_context.Facility));
        var state = facility.StateId is null ? null : await _context.State.AsNoTracking().FirstOrDefaultAsync(x => x.Id == facility.StateId);

        var model = new FacilityMarketModel
        {
            FacilityName = facility.Name,
            City = facility.City,
            StateAbbr = state?.Abbr,
            StateName = state?.Name,
            StateSlug = state?.Slug,
            BedCount = facility.BedCount,
        };
        if (state is null) return model;

        var sourceKeys = new List<string>();

        // The county: the most populous residential ZIP of the facility's city (the same table the seeder places jobs with);
        // failing that, the county most of the facility's own postings are in.
        string? countyFips = null;
        var zips = ZipPlaceIndex.ResidentialInCity(state.Abbr, facility.City);
        if (zips.Count > 0)
        {
            countyFips = zips.OrderByDescending(x => x.Population ?? 0).ThenBy(x => x.Zip, StringComparer.Ordinal).First().CountyFips;
            model.CountyMethod = "city";
            sourceKeys.Add(ZipKey);
        }
        else
        {
            var modal = (await _context.Job.AsNoTracking()
                    .Where(x => x.FacilityId == facility.Id && !x.IsDeleted && x.CountyFips != null)
                    .Select(x => x.CountyFips!)
                    .ToListAsync())
                .GroupBy(x => x)
                .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal)
                .Select(g => g.Key)
                .FirstOrDefault();
            if (modal is not null)
            {
                countyFips = modal;
                model.CountyMethod = "jobs";
            }
        }

        if (countyFips is not null)
        {
            var county = await _context.CountyProfile.AsNoTracking().FirstOrDefaultAsync(x => x.CountyFips == countyFips);
            model.CountyFips = countyFips;
            model.CountyName = county?.Name;
            if (county is not null) sourceKeys.Add(CountyProfileKey);

            var primary = await _context.ShortageAreaCounty.AsNoTracking()
                .FirstOrDefaultAsync(x => x.CountyFips == countyFips && x.Discipline == ShortageDisciplineConstants.Primary);
            if (primary is not null)
            {
                model.PrimaryCare = new LocationShortageModel
                {
                    Discipline = primary.Discipline,
                    MaxScore = primary.MaxScore,
                    HasGeographic = primary.HasGeographic,
                    GeographicScore = primary.GeographicMaxScore,
                    Coverage = primary.GeographicCoverage,
                    OtherScore = primary.OtherMaxScore,
                    DesignationCount = primary.DesignationCount,
                };
            }

            sourceKeys.Add(HpsaKey);
        }

        // Real hospitals of the facility's size in its state, by contract labor as a share of salaries.
        var hospitals = await _context.HospitalContractLabor.AsNoTracking()
            .Where(x => x.StateId == state.Id && x.TotalSalaries > 0)
            .Select(x => new { x.Beds, x.ContractLaborDirectCare, x.TotalSalaries })
            .ToListAsync();
        var band = BuyerStatistics.BedBand(facility.BedCount);
        var inBand = band is null ? [] : hospitals.Where(x => BuyerStatistics.BedBand(x.Beds) == band).ToList();
        var widened = inBand.Count < MinimumReports;
        var compared = widened ? hospitals : inBand;
        var shares = compared.Select(x => BuyerStatistics.HospitalShare(x.ContractLaborDirectCare, x.TotalSalaries)!.Value).ToList();
        var enough = shares.Count >= MinimumReports;

        var national = await _context.HospitalContractLabor.AsNoTracking().Where(x => x.TotalSalaries > 0)
            .GroupBy(x => 1)
            .Select(g => new { Contract = g.Sum(x => x.ContractLaborDirectCare ?? 0m), Salaries = g.Sum(x => x.TotalSalaries ?? 0m) })
            .FirstOrDefaultAsync();
        model.Hospitals = new FacilityHospitalComparisonModel
        {
            BedBand = band is null ? null : BuyerStatistics.BedBandLabels[band.Value],
            WidenedToState = widened,
            Hospitals = shares.Count,
            Median = enough ? BuyerStatistics.Quantile(shares, 0.5m) : null,
            P25 = enough ? BuyerStatistics.Quantile(shares, 0.25m) : null,
            P75 = enough ? BuyerStatistics.Quantile(shares, 0.75m) : null,
            StateShare = hospitals.Count >= MinimumReports
                ? BuyerStatistics.HospitalShare(hospitals.Sum(x => x.ContractLaborDirectCare ?? 0m), hospitals.Sum(x => x.TotalSalaries ?? 0m))
                : null,
            NationalShare = national is null ? null : BuyerStatistics.HospitalShare(national.Contract, national.Salaries),
        };
        sourceKeys.Add(CostReportKey);

        var quarter = await _context.NursingHomeStaffingState.AsNoTracking().MaxAsync(x => x.Quarter);
        if (quarter is not null)
        {
            var rows = await _context.NursingHomeStaffingState.AsNoTracking().Where(x => x.Quarter == quarter).ToListAsync();
            var own = rows.FirstOrDefault(x => x.StateId == state.Id);
            model.NursingHomeQuarter = quarter;
            model.NursingHomeStateShare = own is null
                ? null
                : BuyerStatistics.AgencyShare(own.RnHours + own.LpnHours + own.CnaHours, own.RnContractHours + own.LpnContractHours + own.CnaContractHours);
            model.NursingHomeNationalShare = BuyerStatistics.AgencyShare(
                rows.Sum(x => x.RnHours + x.LpnHours + x.CnaHours), rows.Sum(x => x.RnContractHours + x.LpnContractHours + x.CnaContractHours));
            sourceKeys.Add(PbjKey);
        }

        model.Sources = await ReadSources(sourceKeys.Distinct().ToArray());
        return model;
    }
}
