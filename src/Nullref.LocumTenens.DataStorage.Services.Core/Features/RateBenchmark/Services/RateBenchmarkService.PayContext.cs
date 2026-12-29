using Nullref.Common.ModelBases.Exceptions;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketData.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketData.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketData.Utilities;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.RateBenchmark.Models;
using Nullref.LocumTenens.Infrastructure;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.RateBenchmark.Services;

public partial class RateBenchmarkService
{
    /// <summary>Hours a pay unit is worth when the advertised range is put on an hourly axis (<see cref="PayHours"/>: a day is 9, a week 40, a year 2,080).</summary>
    internal static decimal HoursPer(CompUnitConstants unit) => unit switch
    {
        CompUnitConstants.Hour => 1m,
        CompUnitConstants.Day => PayHours.HoursPerDay,
        CompUnitConstants.Week => PayHours.HoursPerWeek,
        _ => PayHours.HoursPerYear,
    };

    internal static decimal? ToHourly(decimal? value, CompUnitConstants unit)
        => value is null ? null : Math.Round(value.Value / HoursPer(unit), 2, MidpointRounding.AwayFromZero);

    /// <summary>
    /// Which postings the advertised band is of, in words, when it is not the market asked for ("all Physician postings in Texas"),
    /// so the bar never sets a wider market's pay against the narrower occupation's BLS band without saying so.
    /// </summary>
    private string? DescribeAdvertisedMarket(DbEntity.PayRateSnapshot cell, RateBenchmarkLevelConstants? level)
    {
        if (level is null or RateBenchmarkLevelConstants.Requested) return null;
        var discipline = _serviceConfiguration.DisciplineResolver.Resolve(cell.DisciplineId);
        var specialty = _serviceConfiguration.SpecialtyResolver.Resolve(cell.SpecialtyId);
        var state = _serviceConfiguration.StateResolver.Resolve(cell.StateId);
        var what = specialty is not null ? $"{specialty.Name} postings" : discipline is not null ? $"all {discipline.Name} postings" : "all postings";
        return state is not null ? $"{what} in {state.Name}" : $"{what} nationwide";
    }

    public async Task<PayContextModel> GetPayContext(PayContextQueryModel query)
    {
        var market = ResolveMarket(query.DisciplineSlug, query.SpecialtySlug, query.StateSlug);

        // The credential of the market: the one named, else the specialty's own.
        var disciplineCode = market.Discipline?.Code
            ?? (market.Specialty is { } s ? _serviceConfiguration.DisciplineResolver.Resolve(s.DisciplineId)?.Code : null);
        var soc = OccupationMap.SocFor(disciplineCode, market.Specialty?.Slug);
        var profession = MarketProfessionMap.FindForPosting(disciplineCode, market.Specialty?.Slug);

        var model = new PayContextModel
        {
            HasOccupation = soc is not null,
            SocCode = soc,
            ProfessionKey = profession?.Key,
            StateSlug = market.State?.Slug,
            StateName = market.State?.Name,
        };
        var sourceKeys = new List<string>();

        if (soc is not null)
        {
            var year = await _context.OccupationWage.AsNoTracking().Where(x => x.SocCode == soc).MaxAsync(x => (int?)x.Year);
            if (year is not null)
            {
                var rows = await _context.OccupationWage.AsNoTracking()
                    .Where(x => x.Year == year && (x.SocCode == soc || x.SocCode == OccupationMap.AllHealthcarePractitioners)
                        && (x.StateId == null || x.StateId == (market.State == null ? (Guid?)null : market.State.Id)))
                    .ToListAsync();
                var own = rows.FirstOrDefault(x => x.SocCode == soc && x.StateId == market.State?.Id);
                var national = rows.FirstOrDefault(x => x.SocCode == soc && x.StateId == null);

                model.OccupationTitle = (own ?? national)?.Title;
                model.StaffYear = year;
                model.NationalStaffHourlyP25 = national?.HourlyP25;
                model.NationalStaffHourlyMedian = national?.HourlyMedian;
                model.NationalStaffHourlyP75 = national?.HourlyP75;
                model.StaffHourlyP25 = own?.HourlyP25;
                model.StaffHourlyMedian = own?.HourlyMedian;
                model.StaffHourlyP75 = own?.HourlyP75;
                if (own is null || own.HourlyMedian is null)
                    model.StaffNote = own?.MedianNote is { Length: > 0 } note ? note : "not available";
                sourceKeys.Add(MarketDataService.BlsKey);

                if (market.State is not null)
                {
                    var fallbackState = rows.FirstOrDefault(x => x.SocCode == OccupationMap.AllHealthcarePractitioners && x.StateId == market.State.Id);
                    var fallbackNational = rows.FirstOrDefault(x => x.SocCode == OccupationMap.AllHealthcarePractitioners && x.StateId == null);
                    var (factor, usedFallback) = WageFactor.Compute(
                        own?.HourlyMedian, national?.HourlyMedian, fallbackState?.HourlyMedian, fallbackNational?.HourlyMedian);
                    model.DemoPayFactor = factor;
                    model.DemoPayFactorIsFallback = usedFallback;
                }
            }
        }

        // The advertised side: the board's own snapshot, with the fallback the benchmark already uses.
        var read = await Read(market, null);
        if (read.Cell is { } cell)
        {
            model.HasAdvertised = true;
            model.AdvertisedUnit = read.Unit;
            model.AdvertisedLevel = read.Level;
            model.AdvertisedPostingCount = cell.PostingCount;
            model.AdvertisedMarket = DescribeAdvertisedMarket(cell, read.Level);
            model.AdvertisedHourlyP25 = ToHourly(cell.P25, read.Unit);
            model.AdvertisedHourlyMedian = ToHourly(cell.Median, read.Unit);
            model.AdvertisedHourlyP75 = ToHourly(cell.P75, read.Unit);
        }

        if (market.State is not null)
        {
            var parity = await _context.PriceParity.AsNoTracking()
                .Where(x => x.StateId == market.State.Id && x.AllItems != null)
                .OrderByDescending(x => x.Year)
                .FirstOrDefaultAsync();
            if (parity?.AllItems is { } index and > 0)
            {
                model.StatePriceParity = index;
                if (model.AdvertisedHourlyMedian is { } median)
                    model.AdvertisedMedianAtNationalPrices = Math.Round(median / (index / 100m), 2, MidpointRounding.AwayFromZero);
                sourceKeys.Add(MarketDataService.BeaKey);
            }
        }

        var sources = await _context.MarketDataSource.AsNoTracking()
            .Where(x => sourceKeys.Contains(x.Key))
            .OrderBy(x => x.Name)
            .ToListAsync();
        model.Sources = sources.Select(MarketDataService.ToSourceModel).ToList();
        return model;
    }
}
