using System.Text.Json;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.NpiData.Services;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketIntel.Utilities;

/// <summary>
/// The handful of registry figures this feature keeps, serialized into
/// <c>NpiMarketSnapshot.Payload</c>. A private shape rather than the generated brief so a registry
/// schema change cannot make stored rows unreadable, and so the table holds only what pages use.
/// </summary>
public sealed record BriefPayload(
    int ProviderCount,
    double? Per100k,
    double? StatePer100k,
    double? NationalPer100k,
    double? RetirementExposure,
    double? KnownGraduationShare,
    int NewNpiLast90Days,
    int NewNpiLast12Months,
    string? Source)
{
    public static BriefPayload From(NpiMarketBrief brief) => new(
        brief.ProviderCount,
        brief.Per100k,
        brief.StatePer100k,
        brief.NationalPer100k,
        brief.RetirementExposure,
        brief.KnownGraduationShare,
        brief.NewNpiLast90Days,
        brief.NewNpiLast12Months,
        brief.Source);

    public string ToJson() => JsonSerializer.Serialize(this);

    /// <summary>Null for a payload that no longer parses; the caller treats it as "no snapshot".</summary>
    public static BriefPayload? FromJson(string json)
    {
        try { return JsonSerializer.Deserialize<BriefPayload>(json); }
        catch (JsonException) { return null; }
    }
}
