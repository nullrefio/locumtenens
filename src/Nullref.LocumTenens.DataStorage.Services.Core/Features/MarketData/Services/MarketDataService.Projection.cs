using Nullref.Common.ModelBases.Exceptions;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketData.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketData.Utilities;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketData.Services;

public partial class MarketDataService
{
    public async Task<ProjectionModel> GetProjection(ProjectionQueryModel query)
    {
        var profession = RequireProfession(query.Profession, nameof(query.Profession));

        DbEntity.State? state = null;
        if (!string.IsNullOrWhiteSpace(query.State))
        {
            var term = query.State.Trim();
            state = await _context.State.AsNoTracking()
                .FirstOrDefaultAsync(x => x.IsJobLocation && (x.Slug == term.ToLower() || x.Abbr == term.ToUpper()))
                ?? throw new RequestValidationException(nameof(query.State), "That state is not available.");
        }

        var rows = await _context.WorkforceProjection.AsNoTracking()
            .Where(x => x.Profession == profession.HrsaProfession && x.Rurality == TotalRurality
                && x.StateId == (state == null ? (Guid?)null : state.Id))
            .OrderBy(x => x.Year)
            .ToListAsync();

        // A state HRSA publishes no supply for has rows with no figures; those are not a series and are never drawn as zeros.
        var points = rows
            .Where(x => x.Supply != null || x.Demand != null)
            .Select(x => new ProjectionPointModel { Year = x.Year, Supply = x.Supply, Demand = x.Demand, Adequacy = x.Adequacy })
            .ToList();

        return new ProjectionModel
        {
            ProfessionKey = profession.Key,
            ProfessionLabel = profession.Label,
            StateSlug = state?.Slug,
            StateName = state?.Name,
            HasData = points.Count > 0,
            Points = points,
            Sources = await ReadSources(HrsaKey),
            Caveat = "HRSA model output in full-time equivalents (FTEs), rounded by HRSA, not head counts. The projection changes with each release, and some states publish no supply for a profession.",
        };
    }
}
