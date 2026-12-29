using Microsoft.Extensions.Logging;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.NpiCheck.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.NpiCheck.Utilities;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.NpiData.Services;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.NpiCheck.Services;

public interface INpiCheckService
{
    /// <summary>The signed-in clinician's stored result. Never calls the registry.</summary>
    [QueryMethod]
    Task<NpiCheckModel> GetStatus();

    /// <summary>Checks the signed-in clinician's NPI + last name against the registry now.</summary>
    [CommandMethod]
    Task<NpiCheckModel> Check();

    /// <summary>
    /// Re-checks up to <paramref name="max"/> clinicians whose stored result is older than
    /// <see cref="NpiCheckRules.RecheckAfter"/>. Called by the background job, not an API surface
    /// (no query/command attribute). Returns how many were answered by the registry.
    /// </summary>
    Task<int> RecheckDue(int max);
}

/// <summary>
/// Verifies a clinician's NPI number against the public registry through <see cref="INpiDataGateway"/>
/// and stores the result on the clinician row.
/// </summary>
/// <remarks>
/// Three rules carry the design: matching is exact on NPI + last name (no fuzzy matching, so a hit
/// means something); an unreachable registry changes nothing (it is reported, never stored as
/// "not matched"); and only the answer is stored — the exclusion flag is returned to the clinician
/// once and never persisted or shown to a facility.
/// </remarks>
[ScopedLifetime]
public class NpiCheckService : ServiceBase, INpiCheckService
{
    private readonly INpiDataGateway _gateway;

    public NpiCheckService(IServiceConfiguration serviceConfiguration, INpiDataGateway gateway)
        : base(serviceConfiguration)
    {
        _gateway = gateway.ThrowIfArgumentNull();
    }

    public async Task<NpiCheckModel> GetStatus()
    {
        var entity = await LoadSelf();
        return ToModel(entity, reachable: true, isExcluded: null);
    }

    public async Task<NpiCheckModel> Check()
    {
        var entity = await LoadSelf();
        var now = _dateService.CurrentDate;

        if (string.IsNullOrWhiteSpace(entity.NpiNumber))
        {
            return ToModel(entity, reachable: true, isExcluded: null);
        }

        // Inside the cooldown the stored answer is the answer: it stops a button held down from
        // hammering a public API we do not own.
        if (entity.NpiCheckStatus != NpiCheckStatusConstants.NotChecked && NpiCheckRules.IsInCooldown(entity.NpiCheckedAt, now))
        {
            return ToModel(entity, reachable: true, isExcluded: null);
        }

        // A malformed NPI cannot match, so say so without a network call.
        if (!NpiCheckRules.IsWellFormed(entity.NpiNumber.Trim()))
        {
            Record(entity, matched: false, now);
            await _context.SaveChangesAsync();
            return ToModel(entity, reachable: true, isExcluded: null);
        }

        var outcome = await _gateway.Verify(entity.NpiNumber, entity.LastName);
        if (!outcome.Reachable)
        {
            return ToModel(entity, reachable: false, isExcluded: null);
        }

        Record(entity, outcome.IsMatch, now);
        await FillRegistryDetails(entity, outcome.IsMatch);
        await _context.SaveChangesAsync();
        return ToModel(entity, reachable: true, isExcluded: outcome.IsExcluded);
    }

    public async Task<int> RecheckDue(int max)
    {
        var now = _dateService.CurrentDate;
        var cutoff = now - NpiCheckRules.RecheckAfter;

        var due = await _context.Clinician
            .Where(x => x.NpiNumber != null
                && x.NpiCheckStatus != NpiCheckStatusConstants.NotChecked
                && (x.NpiCheckedAt == null || x.NpiCheckedAt <= cutoff))
            .OrderBy(x => x.NpiCheckedAt)
            .Take(Math.Max(0, max))
            .ToListAsync();

        var answered = 0;
        foreach (var entity in due)
        {
            var outcome = await _gateway.Verify(entity.NpiNumber!, entity.LastName);
            if (!outcome.Reachable)
            {
                // The registry is down; the rest would fail the same way, and the stored results stay as they are.
                _logger.LogInformation("NPI recheck stopped early: the registry is unreachable.");
                break;
            }

            Record(entity, outcome.IsMatch, now);
            answered++;
        }

        if (answered > 0) await _context.SaveChangesAsync();
        return answered;
    }

    /// <summary>
    /// For a match, keeps the registry's practice state and primary specialty for display. Best effort:
    /// a failed lookup leaves what was there. A non-match clears them.
    /// </summary>
    private async Task FillRegistryDetails(DbEntity.Clinician entity, bool matched)
    {
        if (!matched)
        {
            entity.NpiRegistrySpecialty = null;
            entity.NpiRegistryState = null;
            return;
        }

        var summary = await _gateway.GetProviderSummary(entity.NpiNumber!.Trim());
        if (summary is null) return;

        entity.NpiRegistrySpecialty = Truncate(summary.Specialty, DbEntity.Clinician.MaxLengthValues.NpiRegistrySpecialty);
        entity.NpiRegistryState = Truncate(summary.State?.ToUpperInvariant(), DbEntity.Clinician.MaxLengthValues.NpiRegistryState);
    }

    private static string? Truncate(string? value, int max)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim().Length <= max ? value.Trim() : value.Trim()[..max];

    private static void Record(DbEntity.Clinician entity, bool matched, DateTime now)
    {
        entity.NpiCheckStatus = matched ? NpiCheckStatusConstants.Matched : NpiCheckStatusConstants.NotMatched;
        entity.NpiCheckedAt = now;
    }

    private async Task<DbEntity.Clinician> LoadSelf()
        => await _context.Clinician
            .FirstOrDefaultAsync(x => x.Id == _userContextService.UserId)
            .ThrowIfNotFoundAsync(nameof(_context.Clinician));

    private static NpiCheckModel ToModel(DbEntity.Clinician entity, bool reachable, bool? isExcluded) => new()
    {
        Status = entity.NpiCheckStatus,
        CheckedTimestamp = entity.NpiCheckedAt?.ToLocalDateTime(),
        RegistryReachable = reachable,
        IsExcluded = isExcluded,
        RegistryState = entity.NpiRegistryState,
        RegistrySpecialty = entity.NpiRegistrySpecialty,
    };
}
