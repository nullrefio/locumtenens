namespace Nullref.LocumTenens.DataStorage;

public class DataContext : Nullref.EFCore.Extensions.ContextBase
{
    // EntityDebugValidator runs on every SaveChanges in Debug builds only (standards.md §5): the
    // database never stores Guid.Empty or DateTime.MinValue / an Unspecified-kind DateTime.
#if DEBUG
    private const bool ValidateData = true;
#else
    private const bool ValidateData = false;
#endif

    public DataContext(IContextStartup startup, DbContextOptions options) : base(startup, options)
    {
        ChangeTracker.LazyLoadingEnabled = false;
    }

    /// <summary>
    /// Maps to the <c>public.calc_distance</c> PostgreSQL function — the haversine great-circle
    /// distance in miles that <c>C:\code\Nullref.GeoLocation</c> uses for its own radius search,
    /// so the job board and the geolocation service agree about what "within 50 miles" means.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The function is created by <c>CalcDistanceFunction.EnsureAsync</c> in the migrations host,
    /// not by a migration: <c>dotnet ef migrations add</c> only scaffolds table and column changes
    /// from the model and has no way to know about hand-written SQL.
    /// </para>
    /// <para>
    /// Calling this method directly throws. It only has meaning inside an EF Core LINQ query, where
    /// the call is translated to the SQL function rather than run as C#. The in-memory provider
    /// both test projects use cannot translate a mapped <c>DbFunction</c> at all, so a radius
    /// search reaching this call is untested there by design — see <c>JobService.ApplyRadiusFilter</c>
    /// — and is only exercised against real PostgreSQL.
    /// </para>
    /// </remarks>
    public static double CalcDistance(double latitude1, double longitude1, double latitude2, double longitude2)
        => throw new NotSupportedException("This method is a database function stub and can only be used inside an EF Core LINQ query.");

    public virtual DbSet<Discipline> Discipline { get; protected set; } = null!;
    public virtual DbSet<Specialty> Specialty { get; protected set; } = null!;
    public virtual DbSet<Region> Region { get; protected set; } = null!;
    public virtual DbSet<State> State { get; protected set; } = null!;
    public virtual DbSet<JobType> JobType { get; protected set; } = null!;
    public virtual DbSet<Facility> Facility { get; protected set; } = null!;
    public virtual DbSet<FacilityUser> FacilityUser { get; protected set; } = null!;
    public virtual DbSet<HirehubConnection> HirehubConnection { get; protected set; } = null!;
    public virtual DbSet<HirehubSyncRun> HirehubSyncRun { get; protected set; } = null!;
    public virtual DbSet<Clinician> Clinician { get; protected set; } = null!;
    public virtual DbSet<Job> Job { get; protected set; } = null!;
    public virtual DbSet<JobApplication> JobApplication { get; protected set; } = null!;
    public virtual DbSet<SavedJob> SavedJob { get; protected set; } = null!;
    public virtual DbSet<SavedSearch> SavedSearch { get; protected set; } = null!;
    public virtual DbSet<Party> Party { get; protected set; } = null!;
    public virtual DbSet<Conversation> Conversation { get; protected set; } = null!;
    public virtual DbSet<ConversationParticipant> ConversationParticipant { get; protected set; } = null!;
    public virtual DbSet<Message> Message { get; protected set; } = null!;
    public virtual DbSet<NewsArticle> NewsArticle { get; protected set; } = null!;
    public virtual DbSet<JobTemplate> JobTemplate { get; protected set; } = null!;
    public virtual DbSet<Interview> Interview { get; protected set; } = null!;
    public virtual DbSet<InterviewSlot> InterviewSlot { get; protected set; } = null!;
    public virtual DbSet<Offer> Offer { get; protected set; } = null!;
    public virtual DbSet<DeviceToken> DeviceToken { get; protected set; } = null!;
    public virtual DbSet<LicensureCompact> LicensureCompact { get; protected set; } = null!;
    public virtual DbSet<LicensureCompactDiscipline> LicensureCompactDiscipline { get; protected set; } = null!;
    public virtual DbSet<LicensureCompactMember> LicensureCompactMember { get; protected set; } = null!;
    public virtual DbSet<StateLicensingRequirement> StateLicensingRequirement { get; protected set; } = null!;
    public virtual DbSet<ClinicianLicensePlan> ClinicianLicensePlan { get; protected set; } = null!;
    public virtual DbSet<PayRateSnapshot> PayRateSnapshot { get; protected set; } = null!;
    public virtual DbSet<NpiMarketSnapshot> NpiMarketSnapshot { get; protected set; } = null!;
    public virtual DbSet<GsaPerDiemRate> GsaPerDiemRate { get; protected set; } = null!;
    public virtual DbSet<MarketDataSource> MarketDataSource { get; protected set; } = null!;
    public virtual DbSet<ShortageAreaCounty> ShortageAreaCounty { get; protected set; } = null!;
    public virtual DbSet<CountyProfile> CountyProfile { get; protected set; } = null!;
    public virtual DbSet<WorkforceProjection> WorkforceProjection { get; protected set; } = null!;
    public virtual DbSet<OccupationWage> OccupationWage { get; protected set; } = null!;
    public virtual DbSet<PriceParity> PriceParity { get; protected set; } = null!;
    public virtual DbSet<HospitalContractLaborState> HospitalContractLaborState { get; protected set; } = null!;
    public virtual DbSet<NursingHomeStaffingState> NursingHomeStaffingState { get; protected set; } = null!;
    public virtual DbSet<HospitalContractLabor> HospitalContractLabor { get; protected set; } = null!;
    public virtual DbSet<NursingHomeStaffing> NursingHomeStaffing { get; protected set; } = null!;
    public virtual DbSet<PostingsIndex> PostingsIndex { get; protected set; } = null!;
    public virtual DbSet<PasswordResetToken> PasswordResetToken { get; protected set; } = null!;

    // Documents and the parsed resume projection. Every table below carries ClinicianId and
    // (except ClinicianDocument itself) an optional ClinicianDocumentId back to the upload it came
    // from — see ClinicianDocument and ClinicianParsedItemBase.
    public virtual DbSet<ClinicianDocument> ClinicianDocument { get; protected set; } = null!;
    public virtual DbSet<ClinicianEmployment> ClinicianEmployment { get; protected set; } = null!;
    public virtual DbSet<ClinicianEducation> ClinicianEducation { get; protected set; } = null!;
    public virtual DbSet<ClinicianSkill> ClinicianSkill { get; protected set; } = null!;
    public virtual DbSet<ClinicianLanguage> ClinicianLanguage { get; protected set; } = null!;
    public virtual DbSet<ClinicianReference> ClinicianReference { get; protected set; } = null!;
    public virtual DbSet<ClinicianStateLicense> ClinicianStateLicense { get; protected set; } = null!;
    public virtual DbSet<ClinicianAchievement> ClinicianAchievement { get; protected set; } = null!;
    public virtual DbSet<ClinicianAward> ClinicianAward { get; protected set; } = null!;
    public virtual DbSet<ClinicianCertification> ClinicianCertification { get; protected set; } = null!;
    public virtual DbSet<ClinicianCommittee> ClinicianCommittee { get; protected set; } = null!;
    public virtual DbSet<ClinicianCommunityActivity> ClinicianCommunityActivity { get; protected set; } = null!;
    public virtual DbSet<ClinicianFellowship> ClinicianFellowship { get; protected set; } = null!;
    public virtual DbSet<ClinicianInternship> ClinicianInternship { get; protected set; } = null!;
    public virtual DbSet<ClinicianMembership> ClinicianMembership { get; protected set; } = null!;
    public virtual DbSet<ClinicianPresentation> ClinicianPresentation { get; protected set; } = null!;
    public virtual DbSet<ClinicianPublication> ClinicianPublication { get; protected set; } = null!;
    public virtual DbSet<ClinicianResearch> ClinicianResearch { get; protected set; } = null!;
    public virtual DbSet<ClinicianResidency> ClinicianResidency { get; protected set; } = null!;
    public virtual DbSet<ClinicianVolunteer> ClinicianVolunteer { get; protected set; } = null!;

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder.UseLazyLoadingProxies(false);
        optionsBuilder.UseSnakeCaseNamingConvention();
        base.OnConfiguring(optionsBuilder);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Case- and accent-insensitive by default, so "o'brien memorial" finds "O'Brien Memorial"
        // and the email uniqueness index means what a user assumes it means.
        modelBuilder.HasCollation(DatabaseConstantValues.CollationName, locale: "en-u-ks-primary", provider: "icu", deterministic: false);
        modelBuilder.UseCollation(DatabaseConstantValues.CollationName);

        modelBuilder.ApplyIgnoreConfigurations([System.Reflection.Assembly.GetExecutingAssembly()]);
        modelBuilder.ApplyConfigurationsFromAssembly(System.Reflection.Assembly.GetExecutingAssembly());

        modelBuilder
            .HasDbFunction(typeof(DataContext).GetMethod(nameof(CalcDistance))!)
            .HasName("calc_distance")
            .HasSchema("public");

        base.OnModelCreating(modelBuilder);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<string>().UseCollation(DatabaseConstantValues.CollationName);

        //Set all floating point precision to numeric(18,4)
        const string NumericSetting = "numeric(18,4)";
        configurationBuilder.Properties<decimal>().HaveColumnType(NumericSetting);
        configurationBuilder.Properties<decimal?>().HaveColumnType(NumericSetting);
        configurationBuilder.Properties<double>().HaveColumnType(NumericSetting);
        configurationBuilder.Properties<double?>().HaveColumnType(NumericSetting);
        configurationBuilder.Properties<Single>().HaveColumnType(NumericSetting);
        configurationBuilder.Properties<Single?>().HaveColumnType(NumericSetting);
        configurationBuilder.Properties<float>().HaveColumnType(NumericSetting);
        configurationBuilder.Properties<float?>().HaveColumnType(NumericSetting);

        base.ConfigureConventions(configurationBuilder);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        Validate();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        Validate();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void Validate()
    {
        if (!ValidateData) return;
        var list = ChangeTracker.Entries()
            .Where(x => x.State is EntityState.Added or EntityState.Modified)
            .Select(x => x.Entity)
            .OfType<IEntity>()
            .ToList();
        Nullref.Common.EFFunctional.EntityDebugValidator.ValidateDates(list);    // no DateTime.MinValue / Unspecified kind
        Nullref.Common.EFFunctional.EntityDebugValidator.ValidateGuids(list);    // no Guid.Empty
    }

    public virtual void DeleteItem<T>(T entity)
        where T : class, IEntity
    {
        if (entity == null) return;

        // Use the non-generic DbSet to remove the entity regardless of its runtime type.
        // This will attach the entity if it's not being tracked and mark it as Deleted.
        var set = Set<T>();
        set.Remove(entity);
    }
}
