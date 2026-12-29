namespace Nullref.LocumTenens.DataStorage.Configuration;

// The market data tables are written only by the seeder's loader and each is keyed by what the
// build script's aggregate file is keyed by. That natural key is a fluent unique index, one of the
// kinds src/AGENTS.md lists as staying fluent (an [Indexed] composite cannot be unique with the
// pinned Nullref.EFCore.Extensions), and it doubles as the lookup index the reads filter by.

internal class MarketDataSourceConfiguration : IEntityTypeConfiguration<MarketDataSource>
{
    public void Configure(EntityTypeBuilder<MarketDataSource> builder)
    {
        builder.HasIndex(e => e.Key).IsUnique();
    }
}
