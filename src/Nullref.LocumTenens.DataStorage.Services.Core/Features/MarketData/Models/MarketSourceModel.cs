using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketData.Models;

/// <summary>
/// One public source behind the market panels: who publishes it, where to get it, how recent it is and
/// under what licence. What the website's <c>SourceNote</c> prints under every public-data panel.
/// </summary>
[ReadOnly(true)]
public class MarketSourceModel : AbstractValidatableModel, IModel
{
    /// <summary>A stable code such as <c>hrsa-projections</c>.</summary>
    [Required]
    [MaxLength(DbEntity.MarketDataSource.MaxLengthValues.Key)]
    public string Key { get; internal set; }

    [Required]
    [MaxLength(DbEntity.MarketDataSource.MaxLengthValues.Name)]
    public string Name { get; internal set; }

    [Required]
    [MaxLength(DbEntity.MarketDataSource.MaxLengthValues.Publisher)]
    public string Publisher { get; internal set; }

    [Required]
    [MaxLength(DbEntity.MarketDataSource.MaxLengthValues.Url)]
    public string Url { get; internal set; }

    [Required]
    [MaxLength(DbEntity.MarketDataSource.MaxLengthValues.Licence)]
    public string Licence { get; internal set; }

    /// <summary>The publisher's own "as of", as it states it (a date, a month, a quarter or a span).</summary>
    [Required]
    [MaxLength(DbEntity.MarketDataSource.MaxLengthValues.AsOf)]
    public string AsOf { get; internal set; }

    [Required]
    public int RowCount { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{Key}: {Name} ({AsOf})";
}

/// <summary>One profession the market pages offer, for the picker.</summary>
[ReadOnly(true)]
public class MarketProfessionModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(60)]
    public string Key { get; internal set; }

    [Required]
    [MaxLength(120)]
    public string Label { get; internal set; }

    [Required]
    [MaxLength(80)]
    public string Group { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{Key}: {Label}";
}
