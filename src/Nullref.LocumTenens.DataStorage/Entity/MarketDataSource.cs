namespace Nullref.LocumTenens.DataStorage.Entity;

/// <summary>
/// One public source behind the market data tables: who publishes it, where it came from, how
/// recent it is and under what licence. Written only by the market data loader from the embedded
/// <c>manifest.json</c>, and read by every panel that shows a <c>SourceNote</c>.
/// </summary>
/// <remarks>
/// Reference data, like <see cref="GsaPerDiemRate"/>: never moved by the seeder's timestamp
/// rebase, because the dates it carries are the publisher's, not the demo's.
/// </remarks>
public class MarketDataSource : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Key = 50;
        public const int Name = 200;
        public const int Publisher = 200;
        public const int Url = 500;
        public const int Licence = 200;
        public const int AsOf = 100;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    /// <summary>A stable code such as <c>hrsa-projections</c>; the loader's upsert key (unique).</summary>
    [Required]
    [MaxLength(MaxLengthValues.Key)]
    public string Key { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.Name)]
    public string Name { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.Publisher)]
    public string Publisher { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.Url)]
    public string Url { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.Licence)]
    public string Licence { get; set; }

    /// <summary>
    /// The publisher's own "as of", as the publisher states it: a date (<c>2025-12-18</c>), a month, a quarter
    /// (<c>2026Q2</c>) or a span. Free text on purpose, because the sources do not agree on a grain.
    /// </summary>
    [Required]
    [MaxLength(MaxLengthValues.AsOf)]
    public string AsOf { get; set; }

    /// <summary>The rows in the aggregate file the build script wrote for this source.</summary>
    [Required]
    public int RowCount { get; set; }
}
