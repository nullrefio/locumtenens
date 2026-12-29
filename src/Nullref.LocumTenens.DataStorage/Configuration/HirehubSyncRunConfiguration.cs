namespace Nullref.LocumTenens.DataStorage.Configuration;

internal class HirehubSyncRunConfiguration : IEntityTypeConfiguration<HirehubSyncRun>
{
    // No relationships: RequestedByFacilityUserId is deliberately a plain id (see the entity remarks).
    public void Configure(EntityTypeBuilder<HirehubSyncRun> builder)
    {
    }
}
