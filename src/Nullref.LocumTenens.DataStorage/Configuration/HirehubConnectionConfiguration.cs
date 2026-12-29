namespace Nullref.LocumTenens.DataStorage.Configuration;

internal class HirehubConnectionConfiguration : IEntityTypeConfiguration<HirehubConnection>
{
    // No relationships: SavedByFacilityUserId is deliberately a plain id (see the entity remarks).
    public void Configure(EntityTypeBuilder<HirehubConnection> builder)
    {
    }
}
