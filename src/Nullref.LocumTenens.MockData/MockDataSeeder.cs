using Microsoft.EntityFrameworkCore;
using Nullref.Common.EFFunctional;

namespace Nullref.LocumTenens.MockData;

/// <summary>
/// Builds the demo dataset: the LocumTenens taxonomy (34 disciplines, 257 specialties, 59
/// locations, 6 regions, 3 job durations), 60 facilities (one guaranteed per job-location state,
/// so no state directory page is ever empty) with 1–3 users each, 120 clinician
/// logins, a demand-weighted job catalog of roughly 20,000 postings, and a layer of realistic
/// activity on top — applications spread across the pipeline, saved jobs, saved searches and live
/// message threads.
/// </summary>
/// <remarks>
/// <para>
/// <b>All mock data lives in this project only.</b> Every other project assumes the database holds
/// real data; nothing outside here should generate or depend on synthetic rows.
/// </para>
/// <para>
/// Everything is driven by one seeded mulberry32 generator, so a reseeded database is
/// byte-for-byte the same — including the job reference ids, and therefore including every job
/// detail URL. A demo whose links change every time it is rebuilt cannot be written down.
/// </para>
/// <para>
/// <b>The catalog is demand-weighted, not a flat matrix.</b> Each specialty's share of the catalog
/// is its <c>DemandWeight</c> times <paramref name="jobsPerWeightUnit"/>, so Family Practice
/// carries thirty times the postings of Aerospace Medicine. Seeding an equal number per
/// (facility, specialty) pair is the tell that gives a demo away the moment anyone sorts a result
/// list or looks at two specialty pages in a row.
/// </para>
/// <para>
/// <b>The activity layer is not decoration.</b> Without it a freshly seeded database drops a
/// facility user onto an empty inbox and a clinician onto an empty dashboard, which reads as
/// broken rather than as new. It is bounded by a per-facility job count rather than a percentage
/// of the catalog, so its cost does not scale with the catalog size.
/// </para>
/// </remarks>
public static partial class MockDataSeeder
{
    /// <summary>
    /// The clock the whole dataset is built around. Fixed rather than <c>DateTime.UtcNow</c> so a
    /// reseed is reproducible; <see cref="Seed"/> shifts everything relative to the real current
    /// date at the end, so a database seeded months from now still shows jobs posted "3 days ago"
    /// rather than a catalog that is visibly stale.
    /// </summary>
    private static readonly DateTime _base = new(2026, 9, 1, 0, 0, 0, DateTimeKind.Utc);

    private const int RandomSeed = 20260903;

    // 51 states are job locations (TaxonomyData.States, IsJobLocation); this needs to comfortably
    // clear that so every one of them can be guaranteed at least one facility in AddFacilities
    // with room left over for a few states to carry more than one.
    public const int FacilityCount = 60;
    public const int ClinicianCount = 120;

    /// <summary>
    /// Postings per unit of a specialty's <c>DemandWeight</c>. Total weight across the 257
    /// specialties is 831, so the default produces roughly 20,800 jobs. The unit tests pass 1 for
    /// an 831-job catalog that seeds in a couple of seconds.
    /// </summary>
    public const int DefaultJobsPerWeightUnit = 25;

    private const int JobsWithApplicantsPerFacility = 12;
    private const int MaxApplicantsPerJob = 8;
    private const int MaxSavedJobsPerClinician = 6;

    /// <summary>
    /// Every clinician keeps at least this many saved jobs. A clinician with an empty "Saved"
    /// tab teaches nobody what the feature looks like, and it is the tab a demo walkthrough opens
    /// first.
    /// </summary>
    private const int MinSavedJobsPerClinician = 2;
    private const string MockPassword = "test";

    /// <summary>
    /// The share of facilities that keep job templates at all, and the most any of them keeps. A
    /// template list that is never empty teaches nobody what an empty one looks like, and the empty
    /// state is the screen a facility sees on their first day.
    /// </summary>
    private const double FacilitiesWithTemplatesShare = 0.55;

    private const int MaxTemplatesPerFacility = 4;

    /// <summary>
    /// How many accounts of each type get a registered browser. Enough that
    /// <c>INotificationService</c> resolves real recipients on both sides of a conversation, few
    /// enough that the table is not noise — nothing in the demo actually dispatches to them.
    /// </summary>
    private const int ClinicianDeviceCount = 20;

    private const int FacilityUserDeviceCount = 12;

    /// <summary>
    /// The raw invitation token of a seeded pending seat is this prefix plus the seat's email
    /// address, and <see cref="PasswordResetToken.TokenHash"/> is its digest. Deliberately
    /// derivable: an invitation nobody can redeem demonstrates half of the invitation flow, and
    /// every other credential in this dataset is <c>test</c> anyway.
    /// </summary>
    private const string InvitationTokenPrefix = "seeded-invitation-";

    /// <summary>
    /// The number of times an interview round offers, mirroring <c>ProposeInterviewModel</c>'s
    /// <c>MinSlots</c>/<c>MaxSlots</c>. Copied rather than referenced because this project sits
    /// below the service layer and takes no dependency on it; if the rule there changes, seeded
    /// rounds that the API would now refuse are the symptom.
    /// </summary>
    private const int ProposeSlotMin = 2;

    private const int ProposeSlotMax = 5;

    public static void Seed(
        DataContext context,
        bool purgeData = true,
        int jobsPerWeightUnit = DefaultJobsPerWeightUnit,
        ILogger? logger = null,
        bool smallTest = false)
    {
        context.Database.EnsureCreated();

        // Every Add* method below tracks its rows through nothing but scalar FK ids — no
        // navigation-property fixups depend on the change tracker noticing an in-flight edit — so
        // automatic change detection buys this method nothing but a re-scan of every already
        // tracked entity on every single Add() and SaveChanges() call. At the ~20,000-job catalog
        // scale that scan is the dominant cost of a reseed; turned off for the run and restored
        // in a finally so a throw partway through does not leave the context's tracker silently
        // stale for whatever called Seed().
        var autoDetectChangesEnabled = context.ChangeTracker.AutoDetectChangesEnabled;
        context.ChangeTracker.AutoDetectChangesEnabled = false;
        try
        {
            SeedCore(context, purgeData, jobsPerWeightUnit, logger, smallTest);
        }
        finally
        {
            context.ChangeTracker.AutoDetectChangesEnabled = autoDetectChangesEnabled;
        }
    }

    private static void SeedCore(
        DataContext context,
        bool purgeData,
        int jobsPerWeightUnit,
        ILogger? logger,
        bool smallTest)
    {
        if (purgeData)
            PurgeExistingData(context);

        if (context.Job.Any())
        {
            // Already seeded, or running against a populated database. Still worth healing the
            // one thing whose absence silently breaks messaging for every clinician, and seeding
            // News if this database predates that feature.
            BackfillFacilityUserParties(context);
            AddNewsArticles(context);
            // Licensing reference data is the same kind of thing as News: an older seeded database
            // picks it up on its next seed run, and the upsert keeps it current with the CSVs.
            AddLicensing(
                context,
                context.State.ToList().ToDictionary(x => x.Abbr),
                context.Discipline.ToList().ToDictionary(x => x.Code),
                logger,
                smallTest);
            AddGsaPerDiemRates(context, context.State.ToList().ToDictionary(x => x.Abbr), logger);
            // Real public aggregates, same upsert: an older seeded database picks the market data up on its next run.
            if (!smallTest) AddMarketData(context, context.State.ToList().ToDictionary(x => x.Abbr), logger);
            context.SaveChanges();
            return;
        }

        logger?.LogInformation("Seeding taxonomy...");
        var disciplines = AddDisciplines(context);
        var regions = AddRegions(context);
        var states = AddStates(context, regions);
        var jobTypes = AddJobTypes(context);
        var specialties = AddSpecialties(context, disciplines);
        AddNewsArticles(context);
        if (smallTest)
        {
            specialties = specialties.Take(2).ToList();
        }
        context.SaveChanges();

        // After State and Discipline, because every row resolves its state abbreviation and
        // discipline slug against them.
        logger?.LogInformation("Seeding licensing reference data...");
        AddLicensing(context, states, disciplines, logger, smallTest);
        context.SaveChanges();

        // Federal per diem reference for the pay calculator (Rate Benchmarks).
        AddGsaPerDiemRates(context, states, logger);
        context.SaveChanges();

        // Real public aggregates (HRSA, BLS, BEA, CMS, Indeed), never rebased. smallTest fixtures stay minimal:
        // tests that read the market tables call SeedMarketData themselves.
        if (!smallTest)
        {
            logger?.LogInformation("Seeding market data...");
            AddMarketData(context, states, logger);
            context.SaveChanges();
        }

        var rng = Mulberry32(RandomSeed);
        var passwordHash = PasswordHasher.Hash(MockPassword);

        var facilityCount = smallTest ? 1 : FacilityCount;
        var clinicianCount = smallTest ? 1 : ClinicianCount;

        logger?.LogInformation("Seeding {FacilityCount} facilities and their users...", facilityCount);
        var facilities = AddFacilities(context, states, rng, facilityCount);
        var facilityUsers = AddFacilityUsers(context, facilities, states, passwordHash, rng);

        logger?.LogInformation("Seeding {ClinicianCount} clinicians...", clinicianCount);
        var clinicians = AddClinicians(context, states, disciplines, specialties, passwordHash, rng, clinicianCount);
        context.SaveChanges();

        AddJobs(context, disciplines, states, specialties, jobTypes, facilities, facilityUsers, rng, jobsPerWeightUnit, logger);

        // smallTest fixtures are meant to be a minimal, fast base: 1 facility, 1 clinician, no
        // pre-seeded applications/saved jobs/saved searches. Individual tests add whatever
        // activity they need.
        if (!smallTest)
        {
            logger?.LogInformation("Seeding demo activity...");
            AddActivity(context, clinicians, facilities, facilityUsers, rng, logger);
            AddSavedSearches(context, clinicians, specialties, states, rng);
            AddJobTemplates(context, facilities, disciplines, states, specialties, jobTypes, facilityUsers, rng, logger);
            AddClinicianDocuments(context, clinicians, rng, logger);
            AddClinicianCredentials(context, clinicians, states, disciplines, specialties, rng, logger);
            AddDeviceTokens(context, clinicians, facilityUsers, rng);
        }

        RebaseTimestampsToToday(context, logger);

        // After the postings exist. smallTest fixtures stay minimal: tests that want a snapshot compute their own.
        if (!smallTest)
        {
            AddRateSnapshotHistory(context, logger);
            context.SaveChanges();
        }
    }

    /// <summary>
    /// Seeds only the taxonomy — disciplines, regions, states, job types, specialties — with no
    /// facilities, clinicians, jobs or activity layer. For unit tests that need real taxonomy rows
    /// to resolve foreign keys against but build their own minimal accounts/jobs directly, rather
    /// than paying for the full demo-scale catalog on every test.
    /// </summary>
    public static void SeedMinimal(DataContext context)
    {
        context.Database.EnsureCreated();

        if (context.Discipline.Any()) return;

        AddDisciplines(context);
        var regions = AddRegions(context);
        AddStates(context, regions);
        AddJobTypes(context);
        context.SaveChanges();

        // Specialties depend on disciplines already being saved (their DisciplineId FK lookup
        // reads back from the tracked dictionary, which is fine, but re-query for clarity).
        var disciplines = context.Discipline.ToList().ToDictionary(x => x.Code);
        AddSpecialties(context, disciplines);
        context.SaveChanges();
    }

    // ----------------------------------------------------------------------------- housekeeping

    /// <summary>
    /// Wipes the mock data so the seeder can rebuild from a clean slate. Removes the most
    /// dependent tables first, and uses <c>Delete()</c> (<c>Nullref.Common.EFFunctional</c>) — a
    /// bulk delete on PostgreSQL and a tracked <c>RemoveRange</c> against the in-memory provider —
    /// so a reseed of the ~20,000-job catalog does not have to load and track every row it is
    /// about to throw away just to delete it.
    /// </summary>
    private static void PurgeExistingData(DataContext context)
    {
        context.SavedJob.Delete();
        context.SavedSearch.Delete();

        // The pipeline rows hang off JobApplication, so they go before it — a slot hangs off an
        // interview, which hangs off the application, which hangs off the job.
        context.InterviewSlot.Delete();
        context.Interview.Delete();
        context.Offer.Delete();
        context.JobApplication.Delete();
        context.Message.Delete();
        context.ConversationParticipant.Delete();
        context.Conversation.Delete();
        context.Party.Delete();
        // Derived from postings and rebuilt on every seed; nothing references it.
        context.PayRateSnapshot.Delete();
        context.Job.Delete();

        // Both of these are exclusive arcs onto the two account tables, so they have to go before
        // either account type — a device token or an outstanding invitation is a credential that
        // dies with the account it belongs to.
        context.DeviceToken.Delete();
        context.PasswordResetToken.Delete();

        // Templates carry a FacilityId as well as the seat that wrote them.
        context.JobTemplate.Delete();
        context.FacilityUser.Delete();

        // These all carry a ClinicianId FK back to Clinician, so they must be removed before it —
        // otherwise PostgreSQL rejects the Clinician delete with a foreign key violation. Every
        // one of them also carries a ClinicianDocumentId FK back to ClinicianDocument (see
        // ClinicianDocumentService.DeleteParsedRows), so they all have to go before it as well.
        context.ClinicianEmployment.Delete();
        context.ClinicianEducation.Delete();
        context.ClinicianSkill.Delete();
        context.ClinicianLanguage.Delete();
        context.ClinicianReference.Delete();
        // A saved license plan hangs off the clinician. The compact and requirement tables are
        // reference data like the taxonomy and are not purged.
        context.ClinicianLicensePlan.Delete();
        context.ClinicianStateLicense.Delete();
        context.ClinicianAward.Delete();
        context.ClinicianAchievement.Delete();
        context.ClinicianCertification.Delete();
        context.ClinicianCommittee.Delete();
        context.ClinicianCommunityActivity.Delete();
        context.ClinicianFellowship.Delete();
        context.ClinicianInternship.Delete();
        context.ClinicianMembership.Delete();
        context.ClinicianPresentation.Delete();
        context.ClinicianPublication.Delete();
        context.ClinicianResearch.Delete();
        context.ClinicianResidency.Delete();
        context.ClinicianVolunteer.Delete();

        context.ClinicianDocument.Delete();
        context.Clinician.Delete();
        context.Facility.Delete();
        context.SaveChanges();
    }

    /// <summary>
    /// Gives every existing facility user without one a <see cref="Party"/> row.
    /// </summary>
    /// <remarks>
    /// Facility users need their messaging identity up front — a clinician addresses one by party
    /// id before that user has ever logged in or sent anything. A database seeded before that was
    /// true is left with facility users nobody can message, and the symptom is the unhelpful
    /// "no one at this facility is available for messaging yet" on every job page. Self-healing on
    /// every seed run beats a manual database reset.
    /// </remarks>
    private static void BackfillFacilityUserParties(DataContext context)
    {
        // Two simple provider-agnostic queries rather than one correlated NOT EXISTS, so this also
        // works against the in-memory provider.
        var facilityUserIds = context.FacilityUser.Select(u => u.Id).ToList();
        var withParty = context.Party
            .Where(p => p.FacilityUserId != null)
            .Select(p => p.FacilityUserId!.Value)
            .ToHashSet();

        var missing = facilityUserIds.Where(id => !withParty.Contains(id)).ToList();
        if (missing.Count == 0) return;

        foreach (var userId in missing)
            context.Party.Add(new Party { FacilityUserId = userId });

        context.SaveChanges();
    }

    /// <summary>
    /// Shifts every date in the dataset so the catalog reads as current no matter when the seeder
    /// is run.
    /// </summary>
    /// <remarks>
    /// <c>ContextBase</c> stamps <c>CreatedTimestamp</c> on insert, so the "applied 4 days ago"
    /// labels and the dashboard's last-7-days counter need a second pass through the change
    /// tracker (the setter is internal) to spread applications back over the last six weeks —
    /// otherwise every application in the demo reads "today", which is exactly as unconvincing as
    /// it sounds.
    /// </remarks>
    private static void RebaseTimestampsToToday(DataContext context, ILogger? logger)
    {
        var offset = DateTime.UtcNow.Date - _base.Date;
        if (offset == TimeSpan.Zero) return;

        logger?.LogInformation("Rebasing seeded dates by {Days} days so the catalog reads as current", offset.Days);

        context.Job.Update(s => s
            .SetProperty(j => j.PostedDate, j => j.PostedDate + offset)
            .SetProperty(j => j.StartDate, j => j.StartDate + offset)
            .SetProperty(j => j.EndDate, j => j.EndDate == null ? null : j.EndDate.Value + offset)
            // Shifted by the same offset as PostedDate, so time-to-fill — the gap between the
            // two — survives the rebase unchanged. It is the one number on the analytics page
            // that would be silently wrong if either date moved on its own.
            .SetProperty(j => j.FilledDate, j => j.FilledDate == null ? null : j.FilledDate.Value + offset));

        foreach (var application in context.JobApplication.ToList())
        {
            context.Entry(application).Property(nameof(JobApplication.CreatedTimestamp)).CurrentValue =
                application.CreatedTimestamp.Add(offset);
            if (application.StatusChangedTimestamp is { } changed)
                application.StatusChangedTimestamp = changed.Add(offset);
            if (application.ViewedTimestamp is { } viewed)
                application.ViewedTimestamp = viewed.Add(offset);
        }

        // An interview is the one thing here that is often in the *future* — a proposed or
        // confirmed round is the clinician's next week. Without this pass every seeded invitation
        // is an invitation to a date that has already gone by, which is worse than having none:
        // InterviewService's own upcoming query filters them straight back out again.
        foreach (var interview in context.Interview.ToList())
        {
            context.Entry(interview).Property(nameof(Interview.CreatedTimestamp)).CurrentValue =
                interview.CreatedTimestamp.Add(offset);
            interview.StatusChangedTimestamp = interview.StatusChangedTimestamp.Add(offset);
            if (interview.ScheduledStart is { } scheduled) interview.ScheduledStart = scheduled.Add(offset);
        }

        context.InterviewSlot.Update(s => s
            .SetProperty(x => x.ProposedStart, x => x.ProposedStart + offset));

        foreach (var offer in context.Offer.ToList())
        {
            context.Entry(offer).Property(nameof(Offer.CreatedTimestamp)).CurrentValue =
                offer.CreatedTimestamp.Add(offset);
            offer.StatusChangedTimestamp = offer.StatusChangedTimestamp.Add(offset);
            offer.StartDate = offer.StartDate.Add(offset);
            if (offer.ExpiresOn is { } expires) offer.ExpiresOn = expires.Add(offset);
            if (offer.ExtendedTimestamp is { } extended) offer.ExtendedTimestamp = extended.Add(offset);
            if (offer.RespondedTimestamp is { } responded) offer.RespondedTimestamp = responded.Add(offset);
        }

        context.Conversation.Update(s => s
            .SetProperty(x => x.LastMessageTimestamp, x => x.LastMessageTimestamp + offset));

        context.Message.Update(s => s
            .SetProperty(x => x.SentTimestamp, x => x.SentTimestamp + offset));

        context.Clinician.Update(s => s
            .SetProperty(x => x.AvailableFrom, x => x.AvailableFrom == null ? null : x.AvailableFrom.Value + offset));

        // A license that expires next year has to keep expiring next year, because an expired
        // license earns none of profile completeness's twenty points however it is stored —
        // see ProfileCompleteness.LoadCounts, which re-applies the expiry rule on every read.
        context.ClinicianStateLicense.Update(s => s
            .SetProperty(x => x.StartDate, x => x.StartDate == null ? null : x.StartDate.Value + offset)
            .SetProperty(x => x.ExpireDate, x => x.ExpireDate == null ? null : x.ExpireDate.Value + offset)
            .SetProperty(x => x.VerifiedTimestamp, x => x.VerifiedTimestamp == null ? null : x.VerifiedTimestamp.Value + offset));

        context.ClinicianReference.Update(s => s
            .SetProperty(x => x.RequestedTimestamp, x => x.RequestedTimestamp == null ? null : x.RequestedTimestamp.Value + offset)
            .SetProperty(x => x.RespondedTimestamp, x => x.RespondedTimestamp == null ? null : x.RespondedTimestamp.Value + offset));

        context.JobTemplate.Update(s => s
            .SetProperty(x => x.LastUsedTimestamp, x => x.LastUsedTimestamp == null ? null : x.LastUsedTimestamp.Value + offset));

        context.FacilityUser.Update(s => s
            .SetProperty(x => x.InvitedTimestamp, x => x.InvitedTimestamp == null ? null : x.InvitedTimestamp.Value + offset)
            .SetProperty(x => x.AcceptedTimestamp, x => x.AcceptedTimestamp == null ? null : x.AcceptedTimestamp.Value + offset)
            .SetProperty(x => x.LastLoginTimestamp, x => x.LastLoginTimestamp == null ? null : x.LastLoginTimestamp.Value + offset));

        // An outstanding invitation is the point of the row, so its expiry moves with the
        // invite that minted it — otherwise every seeded invitation is a dead link the moment
        // the demo is rebuilt, and the seat screen has nothing left to show but stale ones.
        context.PasswordResetToken.Update(s => s
            .SetProperty(x => x.ExpiresAt, x => x.ExpiresAt + offset)
            .SetProperty(x => x.ConsumedTimestamp, x => x.ConsumedTimestamp == null ? null : x.ConsumedTimestamp.Value + offset));

        context.DeviceToken.Update(s => s
            .SetProperty(x => x.LastSeenTimestamp, x => x.LastSeenTimestamp + offset));

        // A resume uploaded "9 months ago" has to stay 9 months ago relative to today, or the
        // profile-completeness meter's one dated credential drifts out of step with the licenses
        // and references it sits beside. CreatedTimestamp's internal setter keeps this one on the
        // tracked path regardless of provider.
        foreach (var document in context.ClinicianDocument.ToList())
        {
            context.Entry(document).Property(nameof(ClinicianDocument.CreatedTimestamp)).CurrentValue =
                document.CreatedTimestamp.Add(offset);
            if (document.ParsedTimestamp is { } parsed) document.ParsedTimestamp = parsed.Add(offset);
        }

        context.SaveChanges();
    }

    // --------------------------------------------------------------------------------- taxonomy

    private static Dictionary<string, Discipline> AddDisciplines(DataContext context)
    {
        if (context.Discipline.Any())
            return context.Discipline.ToList().ToDictionary(x => x.Code);

        var list = TaxonomyData.Disciplines
            .Select(x => new Discipline
            {
                Code = x.Code,
                Name = x.Name,
                LongName = x.LongName,
                Slug = x.Slug,
                SortOrder = x.SortOrder,
                IsFeatured = x.IsFeatured,
            })
            .ToList();

        context.Discipline.AddRange(list);
        return list.ToDictionary(x => x.Code);
    }

    private static Dictionary<string, Region> AddRegions(DataContext context)
    {
        if (context.Region.Any())
            return context.Region.ToList().ToDictionary(x => x.Name);

        var list = TaxonomyData.Regions
            .Select(x => new Region { Name = x.Name, Slug = x.Slug, SortOrder = x.SortOrder })
            .ToList();

        context.Region.AddRange(list);
        return list.ToDictionary(x => x.Name);
    }

    private static Dictionary<string, State> AddStates(DataContext context, Dictionary<string, Region> regions)
    {
        if (context.State.Any())
            return context.State.ToList().ToDictionary(x => x.Abbr);

        var list = TaxonomyData.States
            .Select(x => new State
            {
                Name = x.Name,
                Abbr = x.Abbr,
                Slug = x.Slug,
                RegionId = regions[x.RegionName].Id,
                IsJobLocation = x.IsJobLocation,
            })
            .ToList();

        context.State.AddRange(list);
        return list.ToDictionary(x => x.Abbr);
    }

    private static Dictionary<string, JobType> AddJobTypes(DataContext context)
    {
        if (context.JobType.Any())
            return context.JobType.ToList().ToDictionary(x => x.Name);

        var list = TaxonomyData.JobTypes
            .Select(x => new JobType { Name = x.Name, Slug = x.Slug, SortOrder = x.SortOrder })
            .ToList();

        context.JobType.AddRange(list);
        return list.ToDictionary(x => x.Name);
    }

    private static List<Specialty> AddSpecialties(DataContext context, Dictionary<string, Discipline> disciplines)
    {
        if (context.Specialty.Any())
            return context.Specialty.ToList();

        var list = TaxonomyData.Specialties
            .Select(x => new Specialty
            {
                Name = x.Name,
                Slug = x.Slug,
                DisciplineId = disciplines[x.DisciplineCode].Id,
                DemandWeight = x.DemandWeight,
                IsFeatured = x.IsFeatured,
            })
            .ToList();

        context.Specialty.AddRange(list);
        return list;
    }

    /// <summary>
    /// Seeds the public News page's press releases from <see cref="_newsArticles"/> — fictional
    /// articles written for this mock site. Follows
    /// the same idempotent shape as the taxonomy adders above: safe to call on an already-seeded
    /// database.
    /// </summary>
    private static void AddNewsArticles(DataContext context)
    {
        if (context.NewsArticle.Any())
            return;

        var list = _newsArticles
            .Select(x => new NewsArticle
            {
                Title = x.Title,
                Slug = x.Slug,
                Summary = x.Summary,
                Text = [.. x.Text],
                PostDate = x.PostDate,
                SourceUrl = x.SourceUrl,
                IsPublished = true,
            })
            .ToList();

        context.NewsArticle.AddRange(list);
    }

    // -------------------------------------------------------------------------------- accounts

    private static List<Facility> AddFacilities(DataContext context, Dictionary<string, State> states, Func<double> rng, int facilityCount = FacilityCount)
    {
        if (context.Facility.Any())
            return context.Facility.ToList();

        // Only real job locations get facilities — the Armed Forces designations exist in the
        // taxonomy for license history, not for postings.
        var jobStates = TaxonomyData.States.Where(x => x.IsJobLocation).ToArray();

        // AddJobs only ever reaches a state through a facility already sitting in it — a job
        // picks a random facility first and inherits that facility's state, it never picks a
        // state directly. With facilities dropped on job-location states uniformly at random,
        // plain chance leaves a chunk of the 51 without a single one, and every page keyed off
        // that state (the location directory, the footer, `/{specialty}-jobs/{state}`) shows a
        // dead "0" forever, reseed after reseed, because the RNG is fixed. So every job-location
        // state is guaranteed one facility up front — a shuffle of the full list, not the
        // original taxonomy order, so state 0 in TaxonomyData is not silently first in line every
        // time — and only facilities beyond that guaranteed set (there are
        // <c>facilityCount - jobStates.Length</c> of them) fall back to the old uniform pick,
        // which is what gives a handful of states more than one facility.
        var shuffledStates = PickN(rng, jobStates, jobStates.Length);
        var stateAssignments = new StateSeed[facilityCount];
        for (var i = 0; i < facilityCount; i++)
            stateAssignments[i] = i < shuffledStates.Count ? shuffledStates[i] : Pick(rng, jobStates);

        var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var facilities = new List<Facility>();

        for (var i = 0; i < facilityCount; i++)
        {
            var stateSeed = stateAssignments[i];
            var state = states[stateSeed.Abbr];
            var city = Pick(rng, stateSeed.Cities);

            string name;
            do
            {
                name = rng() < 0.45
                    ? $"{city} {Pick(rng, _facilityTypes)}"
                    : $"{Pick(rng, _facilityPrefixes)} {Pick(rng, _facilityTypes)}";
            } while (!usedNames.Add(name));

            var setting = Pick(rng, _settings);
            var isOutpatient = setting.Contains("Clinic") || setting.Contains("Ambulatory") || setting.Contains("Group");

            var facility = new Facility
            {
                Name = name,
                Slug = UniqueSlug(SeoSlug.From(name), facilities.Select(x => x.Slug)),
                City = city,
                StateId = state.Id,
                Setting = setting,
                Phone = $"({200 + (int)(rng() * 700)}) {200 + (int)(rng() * 700)}-{1000 + (int)(rng() * 8999)}",
                WebsiteUrl = $"https://www.{SeoSlug.From(name)}.org",
                BedCount = isOutpatient ? null : 40 + (int)(rng() * 700),
                About = BuildFacilityAbout(name, setting, city, stateSeed.Name),
                IsActive = true,
            };

            context.Facility.Add(facility);
            facilities.Add(facility);
        }

        return facilities;
    }

    /// <summary>
    /// The facility seats, one to four per facility, with a role apiece.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The first seat at every facility is the <see cref="FacilityUserRoleConstants.Admin"/> — it is the
    /// account the facility signed up with, and a facility with nobody who can manage seats is a
    /// facility whose seat screen can only be read. Every other seat is invited, which is why only
    /// those carry <see cref="FacilityUser.InvitedTimestamp"/> and
    /// <see cref="FacilityUser.AcceptedTimestamp"/>.
    /// </para>
    /// <para>
    /// The first facility carries one seat of every role, so there is a guaranteed place to look at
    /// a complete seat list; leaving that to the draw would mean a demo where the four-role case
    /// might not exist at all. A small share of invited seats are left pending — inactive, never
    /// accepted, and holding a live or lapsed <see cref="PasswordResetToken"/> — because "invited,
    /// hasn't taken it up" is the state an admin has to be able to see and chase.
    /// </para>
    /// </remarks>
    private static List<FacilityUser> AddFacilityUsers(
        DataContext context,
        List<Facility> facilities,
        Dictionary<string, State> states,
        string passwordHash,
        Func<double> rng)
    {
        if (context.FacilityUser.Any())
            return context.FacilityUser.ToList();

        var users = new List<FacilityUser>();
        var accountNumber = 1;

        for (var facilityIndex = 0; facilityIndex < facilities.Count; facilityIndex++)
        {
            var facility = facilities[facilityIndex];

            // 1-3 users per facility, so the demo covers both the single-recruiter shop and the
            // health system with a team — and so the "one facility-user participant per
            // conversation" rule in MessageService is exercised by real data. The showcase facility
            // is the exception, and only when there is more than one facility to spare: the
            // smallTest fixture seeds exactly one and must stay minimal.
            var isShowcase = facilityIndex == 0 && facilities.Count > 1;
            var drawnUserCount = 1 + (int)(rng() * 3);
            var userCount = isShowcase ? _seatRoles.Length : drawnUserCount;

            for (var i = 0; i < userCount; i++)
            {
                // Drawn unconditionally so the generator advances by the same amount per seat
                // whichever branch names the role — a draw made inside a branch makes every
                // downstream value depend on the branch, which is how a "deterministic" dataset
                // quietly stops being reproducible against an older description of itself.
                var drawnRole = Pick(rng, _invitedSeatRoles);
                var isFounder = i == 0;
                var role = isFounder
                    ? FacilityUserRoleConstants.Admin
                    : isShowcase
                        ? _seatRoles[i]
                        : drawnRole;

                var isPending = !isFounder && rng() < 0.12;

                // A pending seat was invited recently, because InviteTokenLifetime is seven days
                // and an invitation sent last spring with a live token on it is not a state the
                // real service can produce. A seat that did accept was invited whenever.
                var invitedDaysAgo = isPending
                    ? 1 + Math.Floor(rng() * 30)
                    : 20 + Math.Floor(rng() * 400);
                var acceptedDaysAfterInvite = 1 + Math.Floor(rng() * 9);
                var lastLoginDaysAgo = Math.Floor(rng() * 21);

                var invitedAt = isFounder ? (DateTime?)null : _base.AddDays(-invitedDaysAgo);

                var user = new FacilityUser
                {
                    FirstName = Pick(rng, _firstNames),
                    LastName = Pick(rng, _lastNames),
                    Email = $"facility{accountNumber}@test.com",
                    PasswordHash = passwordHash,
                    FacilityId = facility.Id,
                    Role = role,
                    JobTitle = Pick(rng, _facilityJobTitles),
                    City = facility.City,
                    StateId = facility.StateId,
                    PhoneOffice = facility.Phone,
                    IsActive = !isPending,
                    // The first seat (facility1@test.com) is the demo's site admin: the only way into
                    // the Admin section (Admin > HireHub) in a seeded database.
                    IsSiteAdmin = accountNumber == 1,
                    InvitedTimestamp = invitedAt,
                    AcceptedTimestamp = isFounder || isPending
                        ? null
                        : (DateTime?)CapAtBase(invitedAt!.Value.AddDays(acceptedDaysAfterInvite)),
                    LastLoginTimestamp = isPending ? null : (DateTime?)_base.AddDays(-lastLoginDaysAgo),
                };

                context.FacilityUser.Add(user);

                // Messaging identity up front — see BackfillFacilityUserParties for why lazy
                // creation is wrong for this side. A pending seat gets one too, exactly as
                // FacilityUserService.Invite does: the person is addressable from the
                // moment they are invited rather than from their first send.
                context.Party.Add(new Party { FacilityUserId = user.Id });

                if (isPending)
                    context.PasswordResetToken.Add(BuildSeatInvitationToken(user, invitedAt!.Value));

                users.Add(user);
                accountNumber++;
            }
        }

        return users;
    }

    /// <summary>
    /// The outstanding invitation behind a pending seat, shaped exactly as
    /// <c>FacilityUserService.Invite</c> writes one: a digest rather than the token,
    /// <c>IsInvitation = true</c>, and an expiry seven days after the invite went out. Roughly
    /// three in four of them have therefore already lapsed, which is the truthful proportion — a
    /// seat that has sat unaccepted long enough to be visible in a demo has usually sat there
    /// longer than a week.
    /// </summary>
    private static PasswordResetToken BuildSeatInvitationToken(FacilityUser user, DateTime invitedAt)
        => new()
        {
            FacilityUserId = user.Id,
            TokenHash = SecureToken.Hash($"{InvitationTokenPrefix}{user.Email}"),
            ExpiresAt = invitedAt.AddDays(7),
            IsInvitation = true,
        };

    /// <summary>
    /// The 120 demo clinician logins, <c>clinician1@test.com</c> … <c>clinician120@test.com</c>.
    /// </summary>
    /// <remarks>
    /// Every third one is left deliberately sparse. The dashboard's "complete your profile" nudge
    /// and the applicant card's empty state both need something real to render, and a demo where
    /// every profile is perfect proves nothing about either.
    /// </remarks>
    private static List<Clinician> AddClinicians(
        DataContext context,
        Dictionary<string, State> states,
        Dictionary<string, Discipline> disciplines,
        List<Specialty> specialties,
        string passwordHash,
        Func<double> rng,
        int clinicianCount = ClinicianCount)
    {
        if (context.Clinician.Any())
            return context.Clinician.ToList();

        var jobStates = TaxonomyData.States.Where(x => x.IsJobLocation).ToArray();
        // Weighted toward the specialties that actually have postings, so a seeded clinician's
        // dashboard recommendations are never empty.
        var specialtyPool = specialties.Where(x => x.DemandWeight >= 4).ToArray();
        if (specialtyPool.Length == 0) specialtyPool = specialties.ToArray();

        var clinicians = new List<Clinician>();

        for (var i = 0; i < clinicianCount; i++)
        {
            var stateSeed = Pick(rng, jobStates);
            var state = states[stateSeed.Abbr];
            var isSparse = i % 3 == 2;

            var specialty = Pick(rng, specialtyPool);
            var disciplineCode = TaxonomyData.Specialties.First(x => x.Slug == specialty.Slug).DisciplineCode;
            var discipline = disciplines[disciplineCode];
            var years = 2 + (int)(rng() * 28);

            var firstName = Pick(rng, _firstNames);
            var lastName = Pick(rng, _lastNames);

            var clinician = new Clinician
            {
                FirstName = firstName,
                LastName = lastName,
                // Slugged from the name rather than "clinician{i+1}": the public profile page
                // (/lt/{slug}) is meant to read like a real person's URL, the same way
                // Facility.Slug does. UniqueSlug's -2/-3 suffixing handles the name collisions a
                // 120-row pick from a small first/last name pool produces plenty of.
                Slug = UniqueSlug(SeoSlug.From($"{firstName} {lastName}"), clinicians.Select(x => x.Slug)),
                Email = $"clinician{i + 1}@test.com",
                PasswordHash = passwordHash,
                City = Pick(rng, stateSeed.Cities),
                StateId = state.Id,
                PostalCode = (10000 + (int)(rng() * 89999)).ToString(),
                PhoneMobile = $"({200 + (int)(rng() * 700)}) {200 + (int)(rng() * 700)}-{1000 + (int)(rng() * 8999)}",
                IsOpenToWork = rng() < 0.85,
                IsActive = true,
            };

            if (!isSparse)
            {
                clinician.DisciplineId = discipline.Id;
                clinician.SpecialtyId = specialty.Id;
                clinician.YearsExperience = years;
                clinician.Headline = string.Format(Pick(rng, _headlineTemplates), specialty.Name, years);
                clinician.NpiNumber = (1_000_000_000L + (long)(rng() * 899_999_999)).ToString();
                clinician.ResumeSummary = string.Format(Pick(rng, _resumeTemplates), specialty.Name, years);
                clinician.LinkedInUrl = $"https://www.linkedin.com/in/{SeoSlug.From($"{clinician.FirstName} {clinician.LastName}")}-{(int)(rng() * 900 + 100)}";
                clinician.AvailableFrom = _base.AddDays(7 + Math.Floor(rng() * 90));
                clinician.LicensedStateAbbrs = BuildLicenses(rng, stateSeed.Abbr, jobStates);
            }
            else
            {
                // A sparse profile still knows its own discipline — that much comes from the
                // sign-up form, so leaving it null would misrepresent what a new account looks like.
                clinician.DisciplineId = discipline.Id;
            }

            context.Clinician.Add(clinician);
            clinicians.Add(clinician);
        }

        return clinicians;
    }

    private static List<string> BuildLicenses(Func<double> rng, string homeAbbr, StateSeed[] jobStates)
    {
        var licenses = new HashSet<string> { homeAbbr };
        var extra = (int)(rng() * 4);
        for (var i = 0; i < extra; i++)
            licenses.Add(Pick(rng, jobStates).Abbr);
        return licenses.OrderBy(x => x).ToList();
    }

    // ------------------------------------------------------------------------------------ jobs

    /// <summary>
    /// Builds the catalog. Each specialty gets <c>DemandWeight × jobsPerWeightUnit</c> postings,
    /// spread across random facilities, so the shape of the board matches the shape of the market.
    /// </summary>
    /// <remarks>
    /// Nearly nine in ten postings come out <see cref="JobStatusConstants.Published"/>, so the public
    /// catalog is the catalog. The rest are spread across the other four states — see
    /// <see cref="DrawJobStatus"/> — because a facility board where every row says the same word
    /// and an analytics page whose status chart is a single bar both demonstrate nothing.
    /// </remarks>
    private static void AddJobs(
        DataContext context,
        Dictionary<string, Discipline> disciplines,
        Dictionary<string, State> states,
        List<Specialty> specialties,
        Dictionary<string, JobType> jobTypes,
        List<Facility> facilities,
        List<FacilityUser> facilityUsers,
        Func<double> rng,
        int jobsPerWeightUnit,
        ILogger? logger)
    {
        if (context.Job.Any()) return;

        var statesById = states.Values.ToDictionary(x => x.Id);
        var citiesByAbbr = TaxonomyData.States.ToDictionary(x => x.Abbr, x => x.Cities);
        var seedBySlug = TaxonomyData.Specialties.ToDictionary(x => x.Slug);
        var facilityArray = facilities.ToArray();
        var writersByFacility = JobWritersByFacility(facilityUsers);

        var locum = jobTypes["Locum Tenens"];
        var permanent = jobTypes["Permanent"];

        var advancedPracticeCodes = new[] { "NP", "PA", "DNP" };
        var anesthesiaCodes = new[] { "CRNA", "CAA" };

        var total = 0;
        var featuredRemaining = 12;

        // JobReferenceIdGenerator draws from a 36^8 (~2.8 trillion) space with no collision
        // checking of its own — negligible odds of a repeat even at full catalog scale
        // (JobsPerWeightUnit: 25, ~20,800 jobs), but track what this run has already handed out
        // and redraw on a repeat anyway, since it costs nothing and keeps the guarantee exact.
        var usedReferenceIds = new HashSet<string>();

        foreach (var specialty in specialties)
        {
            var seed = seedBySlug[specialty.Slug];
            var count = Math.Max(1, seed.DemandWeight * jobsPerWeightUnit);

            for (var n = 0; n < count; n++)
            {
                var facility = Pick(rng, facilityArray);
                var state = statesById[facility.StateId!.Value];
                var city = Pick(rng, citiesByAbbr[state.Abbr]);

                // The discipline is an independent axis, not a property of the specialty: an
                // advanced-practice-friendly specialty draws NP/PA/DNP postings alongside
                // physician ones, which is what makes the discipline filter mean anything.
                var disciplineCode = seed.DisciplineCode;
                if (seed.Flags.HasFlag(SpecialtyFlags.AdvancedPractice) && rng() < 0.42)
                    disciplineCode = Pick(rng, advancedPracticeCodes);
                else if (seed.Flags.HasFlag(SpecialtyFlags.Anesthesia) && rng() < 0.38)
                    disciplineCode = Pick(rng, anesthesiaCodes);

                var discipline = disciplines[disciplineCode];

                // The band follows the discipline the posting actually carries, not the
                // specialty's primary one. An NP covering a family practice clinic is not paid a
                // physician's rate, and quoting one is the sort of detail an industry reader spots
                // on the first result page.
                var baseRate = CompensationBand(disciplineCode, seed.DemandWeight, seed.Flags);

                var isLocum = rng() < 0.78;
                var jobType = isLocum ? locum : permanent;

                var status = DrawJobStatus(rng);

                // A posting that was filled or given up on has usually been up a while, so those
                // two are dated back further than the 45-day window the live board draws from.
                // Without that, time-to-fill is bounded by how recently the posting went up and the
                // whole metric collapses toward a fortnight.
                var postedDaysAgo = status switch
                {
                    JobStatusConstants.Draft => (int)Math.Floor(rng() * 20),
                    JobStatusConstants.Filled => 45 + (int)Math.Floor(rng() * 135),
                    JobStatusConstants.Closed => 30 + (int)Math.Floor(rng() * 120),
                    _ => (int)Math.Floor(rng() * 45),
                };
                var postedDate = _base.AddDays(-postedDaysAgo);

                // A live posting starts in the future; one that is already filled or closed started
                // (or would have started) while it was up. Both draw once, so the branch does not
                // move the generator.
                var startDate = status is JobStatusConstants.Filled or JobStatusConstants.Closed
                    ? postedDate.AddDays(21 + Math.Floor(rng() * 90))
                    : _base.AddDays(7 + Math.Floor(rng() * 120));

                var durationWeeks = isLocum ? 4 + (int)(rng() * 44) : 0;
                var endDate = isLocum ? startDate.AddDays(durationWeeks * 7) : default(DateTime?);

                // Four draws from the main generator, taken and then not used. The job is placed at a real ZIP further
                // down from a generator of its own (see PlaceAtRealZip), but every draw after this one — and with them
                // every reference id and so every job URL — depends on these four having been consumed, so they stay.
                var seededPin = SeededCoordinates(rng, state.Abbr);

                // Most postings are one seat. The ones that are not are what makes
                // JobStatus.Filled mean something more than "somebody was hired": OfferService only
                // stamps a posting filled once its OpenPositions are taken.
                var openPositions = rng() < 0.82 ? 1 : 2 + (int)(rng() * 3);

                // Long-tailed rather than uniform: most postings are looked at by a handful of
                // people and a few are looked at by hundreds. A draft has never been visible to
                // anyone, so its count is zero rather than small — the public detail read is the
                // only thing that increments this.
                var viewCount = status == JobStatusConstants.Draft
                    ? 0
                    : (int)Math.Round(Math.Pow(rng(), 2.6) * 240);

                var writers = writersByFacility.GetValueOrDefault(facility.Id, []);
                var createdBy = writers.Length == 0 ? (Guid?)null : Pick(rng, writers).Id;

                var (compUnit, compValue, compValueMax) = BuildCompensation(rng, baseRate, isLocum, disciplineCode);
                // Scaled by the state's BLS wage ratio for the occupation: arithmetic only, no draw (D5b).
                (compValue, compValueMax) = ScaleSeededPay(compUnit, compValue, compValueMax, state.Abbr, disciplineCode, specialty.Slug);

                var referenceId = JobReferenceIdGenerator.Generate(rng);
                while (!usedReferenceIds.Add(referenceId))
                    referenceId = JobReferenceIdGenerator.Generate(rng);

                var isTelehealth = rng() < 0.07;

                var title = BuildTitle(rng, specialty.Name, discipline, city, state, isLocum, isTelehealth);

                // A real, residential ZIP in the job's own city, chosen by population from a generator keyed on the
                // reference id; the city (and so the title) is untouched.
                var place = PlaceAtRealZip(referenceId, state.Abbr, city, seededPin);

                var job = new Job
                {
                    ReferenceId = referenceId,
                    Title = title,
                    Summary = $"{specialty.Name} · {discipline.Name} · {city}, {state.Abbr} · {jobType.Name} · Job {referenceId}",
                    DisciplineId = discipline.Id,
                    SpecialtyId = specialty.Id,
                    JobTypeId = jobType.Id,
                    StateId = state.Id,
                    City = city,
                    Zip = place.Zip,
                    Latitude = place.Latitude,
                    Longitude = place.Longitude,
                    CountyFips = place.CountyFips,
                    FacilityId = facility.Id,
                    Setting = facility.Setting,
                    StartDate = startDate,
                    EndDate = endDate,
                    DurationWeeks = durationWeeks,
                    HoursPerWeek = Pick(rng, _hoursPerWeek),
                    Shift = Pick(rng, _shifts),
                    Call = Pick(rng, _calls),
                    CompUnit = compUnit,
                    CompValue = compValue,
                    CompValueMax = compValueMax,
                    IsTelehealth = isTelehealth,
                    IsBoardCertificationRequired = rng() < 0.72,
                    Requirements = PickN(rng, _requirementBank, 4 + (int)(rng() * 3)),
                    Highlights = PickN(rng, _highlightBank, 3 + (int)(rng() * 3)),
                    Description = BuildDescription(facility.Name, facility.Setting!, city, state.Name, specialty.Name, discipline.LongName, startDate, isLocum),
                    PostedDate = postedDate,
                    // Only a published posting can be featured: the home page's featured strip reads
                    // through the same published filter as everything else, so a featured draft
                    // would silently spend one of the twelve slots on a row nobody can see.
                    IsFeatured = featuredRemaining > 0 && status == JobStatusConstants.Published && seed.DemandWeight >= 10 && rng() < 0.02,
                    IsHot = postedDaysAgo < 7 && rng() < 0.12,
                    OpenPositions = openPositions,
                    Status = status,
                    // Set here rather than left to AddActivity's hires, because time-to-fill has to
                    // describe the whole board and not only the dozen postings per facility that
                    // carry seeded applicants. AddActivity stamps the rest — see FillJobIfHired.
                    FilledDate = status == JobStatusConstants.Filled
                        ? postedDate.AddDays(DrawTimeToFillDays(rng, postedDaysAgo))
                        : (DateTime?)null,
                    ViewCount = viewCount,
                    CreatedByFacilityUserId = createdBy,
                    // IsActive and IsDeleted stay the soft-delete pair the whole service layer
                    // filters on; Status is the editorial state on top of it. A paused or filled
                    // posting is still a live row — see JobStatus.
                    IsActive = true,
                    IsDeleted = false,
                };

                if (job.IsFeatured) featuredRemaining--;

                context.Job.Add(job);
                total++;
            }

            // Saving per specialty rather than at the end keeps the change tracker from holding
            // twenty thousand entities at once, which is the difference between a seed that
            // finishes and one that runs the machine out of memory.
            context.SaveChanges();
            logger?.LogDebug("Seeded {Count} {Specialty} jobs", count, specialty.Name);
        }

        logger?.LogInformation("Seeded {Total} job postings across {SpecialtyCount} specialties", total, specialties.Count);
    }

    /// <summary>
    /// The publishing state of one posting.
    /// </summary>
    /// <remarks>
    /// Weighted so the public board is essentially the whole catalog — the point of the demo is a
    /// site with twenty thousand live jobs on it, and a seeder that quietly held a tenth of them
    /// back would make every count on every page wrong by a tenth. The minority exists for the two
    /// screens that have nothing to show without it: the facility's own board, where every row
    /// saying "Published" makes the status column look broken, and the analytics status chart,
    /// where it makes a single bar.
    /// </remarks>
    private static JobStatusConstants DrawJobStatus(Func<double> rng)
    {
        var draw = rng();
        return draw switch
        {
            < 0.880 => JobStatusConstants.Published,
            < 0.915 => JobStatusConstants.Draft,
            < 0.945 => JobStatusConstants.Paused,
            < 0.982 => JobStatusConstants.Filled,
            _ => JobStatusConstants.Closed,
        };
    }

    /// <summary>
    /// Days between a posting going up and being filled.
    /// </summary>
    /// <remarks>
    /// Right-skewed on purpose: squaring a uniform draw puts the median around five weeks and
    /// leaves a long tail out past three months, which is the shape locums fill times actually
    /// have. A uniform draw would make the median and the mean agree, and the analytics page
    /// reports both — two identical numbers side by side is the tell that neither came from
    /// anything real. Clamped to the posting's own age so a filled posting is never filled in the
    /// future.
    /// </remarks>
    private static double DrawTimeToFillDays(Func<double> rng, int postedDaysAgo)
    {
        var days = 8 + Math.Pow(rng(), 2.0) * 120;
        return Math.Min(days, Math.Max(2, postedDaysAgo - 2));
    }

    /// <summary>
    /// A ZIP and a coordinate pair for a posting, from a per-state centroid plus a jitter drawn
    /// from the seeded generator.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>These are seeded approximations and nothing more.</b> A real posting's coordinates are
    /// resolved on every write by <c>JobService.ResolveJobCoordinates</c>, which asks the
    /// GeoLocation ApiGateway about the posting's ZIP and falls back to its city and state. This
    /// seeder has no network and has to stay deterministic, so it cannot make that call — and the
    /// two are not expected to agree. What they have to agree about is only the thing the radius
    /// facet needs: a pin somewhere plausible inside the right state, so "within 100 miles of
    /// Denver" returns Colorado postings and not Maine ones.
    /// </para>
    /// <para>
    /// The ZIPs are built the same way, from a per-state prefix plus two digits from the generator.
    /// A real ZIP identifies a delivery area; these only identify a state. Nothing shows a
    /// clinician the ZIP — <c>Job.Zip</c> exists so the service can geocode — so plausible is the
    /// whole requirement.
    /// </para>
    /// </remarks>
    private static (double Latitude, double Longitude, string Zip) SeededCoordinates(Func<double> rng, string stateAbbr)
    {
        var geo = _stateGeoSeeds.GetValueOrDefault(stateAbbr, _nationalGeoSeed);

        // Roughly a third of a degree either way — a bit under 25 miles of latitude, so postings
        // scatter across a state rather than stacking on one pin, without spilling out of the
        // small states into the sea.
        var latitude = Math.Round(geo.Latitude + (rng() - 0.5) * 0.7, 4);
        var longitude = Math.Round(geo.Longitude + (rng() - 0.5) * 0.9, 4);
        var zip = $"{geo.ZipPrefix:D3}{(int)(rng() * 100):D2}";

        return (latitude, longitude, zip);
    }

    /// <summary>The salt that keeps real-ZIP placement's generators apart from every other derived generator.</summary>
    private const int ZipPlacementSalt = 0x5A495053;

    /// <summary>
    /// Where a seeded job really is: a residential ZIP in <paramref name="city"/>, chosen by population, or in the state
    /// when the city is not in the ZIP table, with that ZIP's own coordinates and county.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The choice comes from a <b>separate</b> generator seeded from <paramref name="key"/> (the job's reference id), as
    /// <c>AddRateSnapshotHistory</c> does. Drawing it from the main generator would move every draw after it, and a job's
    /// reference id is one of those draws: every job URL — which may already be in a printed mailer — would change. Keyed on
    /// the reference id, a job's ZIP is also the same whichever order jobs are generated in.
    /// </para>
    /// <para>
    /// If the ZIP table has nothing for the state (it has every state and DC), the original seeded pin is kept and the
    /// county is left null, so the job simply has no shortage badge.
    /// </para>
    /// </remarks>
    private static (string Zip, double Latitude, double Longitude, string? CountyFips) PlaceAtRealZip(
        string key, string stateAbbr, string? city, (double Latitude, double Longitude, string Zip) seededPin)
    {
        var candidates = ZipPlaceIndex.ResidentialInCity(stateAbbr, city);
        if (candidates.Count == 0)
            candidates = ZipPlaceIndex.ResidentialInState(stateAbbr);
        if (candidates.Count == 0)
            return (seededPin.Zip, seededPin.Latitude, seededPin.Longitude, null);

        var rng = Mulberry32(RandomSeed ^ ZipPlacementSalt ^ StableHash(key));
        var zip = ZipPlaceIndex.PickByPopulation(candidates, rng());
        return (zip.Zip, zip.Latitude, zip.Longitude, zip.CountyFips);
    }

    /// <summary>FNV-1a over the UTF-16 code units: stable across runtimes, unlike <c>string.GetHashCode</c>.</summary>
    private static int StableHash(string text)
    {
        unchecked
        {
            var hash = (uint)2166136261;
            foreach (var ch in text)
                hash = (hash ^ ch) * 16777619u;
            return (int)hash;
        }
    }

    /// <summary>
    /// The active seats at each facility that may write a posting, an interview or an offer —
    /// everything except <see cref="FacilityUserRoleConstants.Viewer"/>, which the service layer refuses
    /// those writes to. Attributing a seeded posting to a seat that could not have written it puts
    /// the demo in a state the API would never produce.
    /// </summary>
    private static Dictionary<Guid, FacilityUser[]> JobWritersByFacility(List<FacilityUser> facilityUsers)
        => facilityUsers
            .Where(x => x.IsActive && x.Role != FacilityUserRoleConstants.Viewer)
            .GroupBy(x => x.FacilityId)
            .ToDictionary(x => x.Key, x => x.ToArray());

    /// <summary>
    /// Holds a timestamp at the base date. Everything in this file is built backwards from
    /// <see cref="_base"/>, and a "two days after they applied" that lands tomorrow is how a demo
    /// ends up showing an interview that was completed in the future.
    /// </summary>
    private static DateTime CapAtBase(DateTime value) => value > _base ? _base : value;

    /// <summary>
    /// Holds a timestamp at or after <paramref name="floor"/>. The pipeline timestamps are dated
    /// backwards from <see cref="_base"/> so that "extended last Tuesday" means what it says, which
    /// can otherwise put an offer before the application it was made on.
    /// </summary>
    private static DateTime NotBefore(DateTime value, DateTime floor) => value < floor ? floor : value;

    /// <summary>
    /// A plausible hourly band for a discipline, nudged by how in-demand the specialty is.
    /// </summary>
    /// <remarks>
    /// Two things this gets right that a single flat number would not. Real locums rates track
    /// scarcity, so a board where a neurosurgeon and a family practitioner are quoted the same
    /// figure is one nobody in the industry will believe for a second. And within physicians the
    /// spread is enormous — primary care and outpatient work sit around $120–220/hr while surgical
    /// and procedural subspecialties run $200–360 — so the advanced-practice flag, which marks
    /// exactly the primary-care-shaped specialties, is reused here to separate the two.
    /// </remarks>
    private static (int Low, int High) CompensationBand(string disciplineCode, int demandWeight, SpecialtyFlags flags)
    {
        var (low, high) = disciplineCode switch
        {
            "NP" or "DNP" => (68, 105),
            "PA" => (72, 110),
            "CRNA" => (165, 250),
            "CAA" => (105, 160),
            "PsyD" or "PhD" => (85, 145),
            "LCSW" or "LMSW" or "LPC" or "LCPC" or "LMHC" or "LMFT" => (55, 90),
            "AuD" => (65, 105),
            "DDS" or "DMD" => (110, 190),
            "DPM" => (95, 150),
            "MP" or "CMD" => (85, 140),
            "BCBA" => (60, 95),
            _ => flags.HasFlag(SpecialtyFlags.AdvancedPractice) ? (120, 220) : (200, 360),
        };

        // Scarce specialties pay more. Capped so the long tail does not run away.
        var premium = Math.Min(0.35, demandWeight * 0.004);
        return ((int)(low * (1 + premium)), (int)(high * (1 + premium)));
    }

    /// <summary>
    /// Picks a unit and a value. Locums work is quoted hourly, daily or — most often on this site —
    /// weekly, frequently as a band; permanent placements are annual salaries.
    /// </summary>
    private static (CompUnitConstants Unit, decimal Value, decimal? ValueMax) BuildCompensation(
        Func<double> rng,
        (int Low, int High) band,
        bool isLocum,
        string disciplineCode)
    {
        var perHour = (int)Math.Round(band.Low + rng() * (band.High - band.Low));

        if (!isLocum)
        {
            // A permanent salary is not a locums rate times 2,000 hours, for two reasons.
            // Locums pay carries a premium of roughly a third for the lack of benefits, the
            // travel and the lack of security — hence the discount. And permanent roles cluster
            // toward the *bottom* of the rate band rather than spanning it, because the top of
            // the band is where the hard-to-fill short-notice coverage lives. Drawing from the
            // full band and converting at face value produces half-million-dollar hospitalist
            // salaries, which is exactly the number that makes an industry reader stop trusting
            // everything else on the page.
            const double LocumsPremiumDiscount = 0.62;
            const double PermanentBandShare = 0.6;
            var permanentRate = band.Low + rng() * (band.High - band.Low) * PermanentBandShare;
            var annual = (int)Math.Round(permanentRate * 2000 * LocumsPremiumDiscount / 5000.0) * 5000;
            var top = rng() < 0.55 ? annual + (int)Math.Round(annual * 0.18 / 5000.0) * 5000 : (decimal?)null;
            return (CompUnitConstants.Year, annual, top);
        }

        var draw = rng();
        if (draw < 0.42)
        {
            var weekly = (int)Math.Round(perHour * PayHours.HoursPerWeek / 100.0) * 100;
            var top = rng() < 0.6 ? weekly + (int)Math.Round(weekly * 0.25 / 100.0) * 100 : (decimal?)null;
            return (CompUnitConstants.Week, weekly, top);
        }

        if (draw < 0.68 && disciplineCode == "Physician")
        {
            var daily = (int)Math.Round(perHour * PayHours.HoursPerDay / 50.0) * 50;
            var top = rng() < 0.5 ? daily + (int)Math.Round(daily * 0.2 / 50.0) * 50 : (decimal?)null;
            return (CompUnitConstants.Day, daily, top);
        }

        var hourlyTop = rng() < 0.5 ? perHour + 5 + (int)(rng() * 40) : (decimal?)null;
        return (CompUnitConstants.Hour, perHour, hourlyTop);
    }

    /// <summary>
    /// Titles carry the specialty, the credential and the place, because that is what a clinician
    /// scans a result list for and what a search engine indexes. The suffix varies so a page of
    /// twenty-five results does not read as twenty-five copies of one row.
    /// </summary>
    private static string BuildTitle(
        Func<double> rng,
        string specialtyName,
        Discipline discipline,
        string city,
        State state,
        bool isLocum,
        bool isTelehealth)
    {
        var place = rng() < 0.45 ? state.Name : $"{city}, {state.Abbr}";
        var credential = discipline.Code == "Physician" ? "Physician" : discipline.Code;
        var work = isTelehealth ? "Telehealth" : isLocum ? "Locum Tenens" : "Permanent";
        var suffix = Pick(rng, _titleSuffixes);

        return $"{specialtyName} {credential} — {work} in {place} | {suffix}";
    }

    /// <summary>
    /// The three paragraphs of a posting's description.
    /// </summary>
    /// <remarks>
    /// <paramref name="startDate"/> is nullable because a <see cref="JobTemplate"/> uses this too
    /// and a template has no start date — that is precisely the part of a posting that changes
    /// between two runs of the same assignment. With no date the opening sentence simply does not
    /// name one, rather than naming a placeholder somebody would have to remember to replace.
    /// </remarks>
    private static List<string> BuildDescription(
        string facility,
        string setting,
        string city,
        string stateName,
        string specialtyName,
        string disciplineLongName,
        DateTime? startDate,
        bool isLocum)
    {
        var engagement = isLocum ? "locum tenens assignment" : "permanent position";
        var beginning = startDate is { } start ? $" beginning {start:MMMM d, yyyy}" : string.Empty;
        var p1 = $"{facility}, {Article(setting)} {setting.ToLowerInvariant()} in {city}, {stateName}, is seeking {Article(disciplineLongName)} {disciplineLongName.ToLowerInvariant()} in {specialtyName} for a {engagement}{beginning}. The service is well established, the support staff is experienced, and the incoming provider joins an existing team rather than building one from scratch.";
        var p2 = "Credentialing and privileging are handled end to end by our team, with travel, lodging and malpractice coverage arranged before your first shift. Licensing support is available for providers who are not yet licensed in the state, including expedited processing through the Interstate Medical Licensure Compact where it applies.";
        var p3 = "Reach out to see the full schedule, the current case mix and the compensation details. A consultant will come back to you within one business day with the assignment specifics and next steps.";
        return [p1, p2, p3];
    }

    private static string BuildFacilityAbout(string name, string setting, string city, string stateName)
        => $"{name} is {Article(setting)} {setting.ToLowerInvariant()} serving {city} and the surrounding {stateName} region. The organization works with locum tenens and permanent providers across a broad range of specialties, and handles credentialing, privileging and onboarding through a dedicated provider services team.";

    /// <summary>
    /// "a" or "an". Trivial, and the reason it exists is that "a Ambulatory Surgery Center" and
    /// "a advanced practice provider" are the two most common tells that copy was assembled by a
    /// template rather than written — on a page whose whole job is to look credible.
    /// </summary>
    private static string Article(string following)
        => following.Length > 0 && "AEIOUaeiou".Contains(following[0]) ? "an" : "a";

    // -------------------------------------------------------------------------- demo activity

    /// <summary>
    /// Applications, saved jobs and live message threads.
    /// </summary>
    /// <remarks>
    /// Bounded by <see cref="JobsWithApplicantsPerFacility"/> rather than by a share of the
    /// catalog, so this stays cheap whether the catalog is 800 jobs or 20,000. The stage
    /// distribution is weighted toward the early pipeline, which is what a real inbox looks like:
    /// most applications are new or reviewed, a few are interviewing, very few are hired.
    /// </remarks>
    private static void AddActivity(
        DataContext context,
        List<Clinician> clinicians,
        List<Facility> facilities,
        List<FacilityUser> facilityUsers,
        Func<double> rng,
        ILogger? logger)
    {
        if (context.JobApplication.Any()) return;

        var clinicianArray = clinicians.ToArray();
        var partyByClinicianId = new Dictionary<Guid, Party>();
        var facilityUsersByFacility = facilityUsers
            .GroupBy(x => x.FacilityId)
            .ToDictionary(x => x.Key, x => x.ToList());

        var writersByFacility = JobWritersByFacility(facilityUsers);

        var facilityUserParties = context.Party
            .Where(x => x.FacilityUserId != null)
            .ToDictionary(x => x.FacilityUserId!.Value, x => x);

        var applicationCount = 0;
        var conversationCount = 0;
        var interviewCount = 0;
        var offerCount = 0;

        foreach (var facility in facilities)
        {
            // Ordered by reference id rather than by posted date, which is as close to a random
            // sample of this facility's board as an ordered query gets. Oldest-first stopped being
            // a sample the moment postings gained a status: a filled or closed posting is dated
            // months back, so "the twelve oldest" would be almost entirely the minority that is no
            // longer live, and the demo inbox would be full of applications to jobs nobody can be
            // hired into. Drafts are excluded outright — a draft has never been visible to a
            // clinician, so an application to one is a row the platform cannot produce.
            var jobs = context.Job
                .Where(x => x.FacilityId == facility.Id && x.Status != JobStatusConstants.Draft)
                .OrderBy(x => x.ReferenceId)
                .Take(JobsWithApplicantsPerFacility)
                .ToList();

            if (jobs.Count == 0) continue;

            var recruiter = facilityUsersByFacility.TryGetValue(facility.Id, out var list) && list.Count > 0
                ? list[0]
                : null;

            var writers = writersByFacility.GetValueOrDefault(facility.Id, []);

            foreach (var job in jobs)
            {
                var applicants = 1 + (int)(rng() * MaxApplicantsPerJob);
                var used = new HashSet<Guid>();
                var accepted = 0;
                var hiredAt = (DateTime?)null;
                var actualApplicants = 0;

                for (var i = 0; i < applicants; i++)
                {
                    var clinician = Pick(rng, clinicianArray);
                    if (!used.Add(clinician.Id)) continue;

                    var status = DrawStatus(rng);

                    // Dated from the posting rather than from the base date, because an application
                    // that predates the job it is on is the one incoherence a facility user would
                    // notice immediately — their own board would show it. The forty-two day window
                    // is kept, and simply clipped on both ends by how long the posting has been up.
                    var daysSincePosted = (_base - job.PostedDate).TotalDays;
                    var appliedAt = job.PostedDate.AddDays(
                        Math.Min(daysSincePosted, 0.25 + rng() * Math.Min(42.0, daysSincePosted)));

                    var isViewed = status != JobApplicationStatusConstants.New;
                    var isWithdrawn = rng() < 0.06;
                    var isArchived = !isWithdrawn && rng() < 0.09;

                    var application = new JobApplication
                    {
                        ClinicianId = clinician.Id,
                        JobId = job.Id,
                        Text = string.Format(Pick(rng, _coverLetterTemplates), job.Title.Split('—')[0].Trim(), job.City),
                        Status = status,
                        Source = DrawApplicationSource(rng),
                        ViewedTimestamp = isViewed ? CapAtBase(appliedAt.AddHours(4 + rng() * 60)) : (DateTime?)null,
                        StatusChangedTimestamp = isViewed ? CapAtBase(appliedAt.AddHours(6 + rng() * 120)) : (DateTime?)null,
                        IsWithdrawn = isWithdrawn,
                        WithdrawnTimestamp = isWithdrawn ? CapAtBase(appliedAt.AddDays(2 + rng() * 10)) : (DateTime?)null,
                        IsArchived = isArchived,
                        ArchivedTimestamp = isArchived ? CapAtBase(appliedAt.AddDays(3 + rng() * 12)) : (DateTime?)null,
                        FacilityNote = isViewed && rng() < 0.4 ? Pick(rng, _facilityNoteTemplates) : null,
                    };

                    context.JobApplication.Add(application);
                    context.Entry(application).Property(nameof(JobApplication.CreatedTimestamp)).CurrentValue = appliedAt;
                    applicationCount++;
                    actualApplicants++;

                    // An application that reached Interviewing got there by being invited to
                    // interview, and one that reached Offer or Hired got there by being offered
                    // something. Seeding the stage without the rows behind it leaves both the
                    // clinician's interview screen and the facility's offer list empty on exactly
                    // the applications that should fill them.
                    if (status is JobApplicationStatusConstants.Interviewing or JobApplicationStatusConstants.Offer or JobApplicationStatusConstants.Hired)
                        interviewCount += AddInterviewRounds(context, application, job, facility, appliedAt, status, writers, rng);

                    if (status is JobApplicationStatusConstants.Offer or JobApplicationStatusConstants.Hired)
                    {
                        var (offers, acceptedAt) = AddOffers(context, application, job, appliedAt, status, writers, rng);
                        offerCount += offers;

                        if (acceptedAt is { } takenAt)
                        {
                            accepted++;
                            hiredAt = hiredAt is { } existing && existing > takenAt ? existing : takenAt;
                        }
                    }

                    // Every applicant needs a messaging identity — the facility's "Message
                    // applicant" action addresses it, and an applicant card with a null party id
                    // renders a dead button.
                    if (!partyByClinicianId.ContainsKey(clinician.Id))
                    {
                        var party = new Party { ClinicianId = clinician.Id };
                        context.Party.Add(party);
                        partyByClinicianId[clinician.Id] = party;
                    }

                    // Roughly a third of applications also carry a live thread, so the Messages
                    // inbox on both sides has something in it without every application generating
                    // noise.
                    if (recruiter is not null && rng() < 0.35)
                    {
                        AddConversation(
                            context,
                            job,
                            partyByClinicianId[clinician.Id],
                            facilityUserParties[recruiter.Id],
                            application.Text,
                            appliedAt,
                            rng);
                        conversationCount++;
                    }
                }

                // Views are written after the applicants are known rather than drawn alongside
                // them, because the two are not independent: a posting nobody opened cannot have
                // eight applications on it, and a demo whose funnel starts narrower than it ends is
                // the first thing anyone reading the analytics page will spot. The baseline drawn
                // in AddJobs stands when it is already the larger number — a posting can be looked
                // at four hundred times and applied to twice.
                var viewsPerApplicant = 9 + (int)(rng() * 26);
                job.ViewCount = Math.Max(job.ViewCount, actualApplicants * viewsPerApplicant + (int)(rng() * 20));

                FillJobIfHired(job, accepted, hiredAt);
            }

            context.SaveChanges();
        }

        // Saved jobs, drawn from the whole catalog rather than the applied-to slice — a clinician
        // saves far more than they apply to, and the two lists overlapping completely would make
        // the "Saved" tab look like a duplicate of "Applied".
        var savedCount = 0;
        foreach (var clinician in clinicians)
        {
            var saves = MinSavedJobsPerClinician +
                (int)(rng() * (MaxSavedJobsPerClinician - MinSavedJobsPerClinician + 1));

            var jobIds = context.Job
                .Where(x => x.IsActive)
                .OrderBy(x => x.ReferenceId)
                .Skip((int)(rng() * 400))
                .Take(saves)
                .Select(x => x.Id)
                .ToList();

            foreach (var jobId in jobIds)
            {
                context.SavedJob.Add(new SavedJob { ClinicianId = clinician.Id, JobId = jobId });
                savedCount++;
            }
        }

        context.SaveChanges();

        logger?.LogInformation(
            "Seeded {Applications} applications, {Interviews} interview rounds, {Offers} offers, " +
            "{Conversations} conversations and {Saved} saved jobs",
            applicationCount, interviewCount, offerCount, conversationCount, savedCount);
    }

    /// <summary>
    /// Stamps a posting filled once its seats are taken, mirroring
    /// <c>OfferService.FillJobIfPositionsExhausted</c>.
    /// </summary>
    /// <remarks>
    /// The rule is the service's, not this file's: a posting is filled when the accepted offers
    /// reach its <c>OpenPositions</c>, and <c>FilledDate</c> is stamped once because
    /// <c>PostedDate</c> → <c>FilledDate</c> is the whole time-to-fill measure. Seeding a hire
    /// without it would leave the demo holding a state the API cannot reach — a posting still
    /// collecting applications for a job somebody has already started.
    /// </remarks>
    private static void FillJobIfHired(Job job, int acceptedOffers, DateTime? hiredAt)
    {
        if (hiredAt is null || acceptedOffers < job.OpenPositions) return;
        if (job.Status == JobStatusConstants.Draft) return;

        job.Status = JobStatusConstants.Filled;
        job.FilledDate ??= NotBefore(hiredAt.Value, job.PostedDate.AddDays(1));
    }

    /// <summary>
    /// Weighted toward the early pipeline. A demo inbox where a third of applicants are already
    /// hired is not an inbox anyone recognizes.
    /// </summary>
    private static JobApplicationStatusConstants DrawStatus(Func<double> rng)
    {
        var draw = rng();
        return draw switch
        {
            < 0.34 => JobApplicationStatusConstants.New,
            < 0.62 => JobApplicationStatusConstants.Reviewed,
            < 0.84 => JobApplicationStatusConstants.Interviewing,
            < 0.94 => JobApplicationStatusConstants.Offer,
            _ => JobApplicationStatusConstants.Hired,
        };
    }

    /// <summary>
    /// Which channel an application arrived through.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The website dominates because it does — three quarters of applications to a job board come
    /// off the board itself, and a source mix that splits evenly across the channels would tell a
    /// facility their referral program is four times the size it is.
    /// </para>
    /// <para>
    /// <see cref="ApplicationSourceConstants.Mobile"/> is deliberately never drawn: this repo has no mobile
    /// app, nothing in the solution sets it, and seeding a channel that does not exist would put a
    /// bar on the analytics source chart for traffic nobody can go and look at. The chart emits
    /// every member with its zero, so the reader still sees that the channel exists — see
    /// <c>HiringAnalyticsService.BuildSourceMix</c>.
    /// </para>
    /// </remarks>
    private static ApplicationSourceConstants DrawApplicationSource(Func<double> rng)
    {
        var draw = rng();
        return draw switch
        {
            < 0.74 => ApplicationSourceConstants.Website,
            < 0.86 => ApplicationSourceConstants.JobAlert,
            < 0.94 => ApplicationSourceConstants.Referral,
            _ => ApplicationSourceConstants.Recruiter,
        };
    }

    /// <summary>
    /// The interview rounds behind an application that got as far as being invited to one.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Rounds before the last one are always <see cref="InterviewStatusConstants.Completed"/>, and so is
    /// every round on an application that has since reached an offer — an application does not get
    /// past a round that was declined or cancelled. That leaves the last round of an application
    /// still sitting at <see cref="JobApplicationStatusConstants.Interviewing"/> as the only place the other
    /// six states can honestly appear, which is where <see cref="DrawInterviewStatus"/> draws.
    /// </para>
    /// <para>
    /// An open round's times are in the future and a closed one's are in the past, because
    /// <c>InterviewService.GetUpcoming</c> filters on exactly that: a proposed round dated last
    /// month is a row the clinician's own interview screen will never show.
    /// </para>
    /// </remarks>
    private static int AddInterviewRounds(
        DataContext context,
        JobApplication application,
        Job job,
        Facility facility,
        DateTime appliedAt,
        JobApplicationStatusConstants stage,
        FacilityUser[] writers,
        Func<double> rng)
    {
        var reachedOffer = stage is JobApplicationStatusConstants.Offer or JobApplicationStatusConstants.Hired;
        var rounds = rng() < (reachedOffer ? 0.45 : 0.24) ? 2 : 1;
        var createdBy = writers.Length == 0 ? (Guid?)null : Pick(rng, writers).Id;

        // Nothing about a round can predate the application it hangs off, so this is the floor for
        // every timestamp below.
        var earliestRoundAt = CapAtBase(appliedAt.AddDays(2 + rng() * 9));

        for (var round = 1; round <= rounds; round++)
        {
            var drawnStatus = DrawInterviewStatus(rng);
            var status = round == rounds && !reachedOffer ? drawnStatus : InterviewStatusConstants.Completed;

            var mode = DrawInterviewMode(rng);
            var duration = Pick(rng, _interviewDurations);
            var isOpen = status is InterviewStatusConstants.Proposed or InterviewStatusConstants.Confirmed or InterviewStatusConstants.Rescheduled;

            // The times are laid out around the date the round is anchored to, and the round's own
            // creation date is then read back off the earliest of them. Doing it in that order is
            // what keeps a round that has already happened entirely in the past: laying the times
            // out forwards from the creation date instead lets the last of five slots land a
            // fortnight from now on an interview marked Completed.
            var anchor = isOpen
                ? _base.AddDays(1 + rng() * 20)
                : NotBefore(_base.AddDays(-(1 + rng() * 20)), earliestRoundAt);

            var interview = new Interview
            {
                JobApplicationId = application.Id,
                Round = round,
                Mode = mode,
                Status = status,
                DurationMinutes = duration,
                // The mode decides which of these two the clients render, so filling in both would
                // hide a bug rather than exercise one — see InterviewMode.
                Location = mode == InterviewModeConstants.OnSite ? Truncate($"{facility.Name}, {job.City}", Interview.MaxLengthValues.Location) : null,
                MeetingUrl = mode == InterviewModeConstants.Video
                    ? $"https://meet.locumtenens.test/{job.ReferenceId.ToLowerInvariant()}-r{round}"
                    : null,
                FacilityNote = rng() < 0.45 ? Pick(rng, _interviewFacilityNotes) : null,
                ClinicianNote = status == InterviewStatusConstants.Declined ? Pick(rng, _interviewDeclineNotes) : null,
                CreatedByFacilityUserId = createdBy,
                StatusChangedTimestamp = earliestRoundAt,
            };

            context.Interview.Add(interview);

            var slots = AddInterviewSlots(context, interview, anchor, forward: isOpen, duration, rng);

            // An open round was proposed as soon as the application reached this point and offers
            // times still to come; a closed one is dated a day before the earliest time it offered.
            // Neither can precede the application it is on.
            var proposedAt = isOpen
                ? earliestRoundAt
                : CapAtBase(NotBefore(slots.Min(x => x.ProposedStart).AddDays(-1), earliestRoundAt));

            context.Entry(interview).Property(nameof(Interview.CreatedTimestamp)).CurrentValue = proposedAt;
            interview.StatusChangedTimestamp = proposedAt;

            // The floor moves with each round, so a second round is proposed after the first and a
            // timeline sorted by creation reads in the order the rounds actually happened.
            earliestRoundAt = CapAtBase(proposedAt.AddDays(1));

            // A time on the interview means the clinician picked one of the slots. Confirmed,
            // Completed and NoShow all imply that; the rest leave ScheduledStart null on purpose —
            // a rescheduled round clears it, exactly as InterviewService.Reschedule does, and a
            // declined one never had it.
            if (status is InterviewStatusConstants.Confirmed or InterviewStatusConstants.Completed or InterviewStatusConstants.NoShow)
            {
                var selected = slots[Math.Min(slots.Count - 1, (int)(rng() * slots.Count))];
                selected.IsSelected = true;
                interview.ScheduledStart = selected.ProposedStart;
                interview.StatusChangedTimestamp = status == InterviewStatusConstants.Confirmed
                    ? CapAtBase(proposedAt.AddHours(4 + rng() * 60))
                    : CapAtBase(selected.ProposedStart.AddHours(1));
            }
        }

        return rounds;
    }

    /// <summary>
    /// The two to five times on offer for one round, laid out one per day either side of
    /// <paramref name="anchor"/>.
    /// </summary>
    /// <remarks>
    /// One slot per day rather than several in an afternoon: a shortlist of times that are all on
    /// the same morning is a diary gap rather than a choice, and distinct days are also what keeps
    /// the times distinct from each other, which <c>InterviewWriteRules</c> requires.
    /// <paramref name="forward"/> is false for a round that has already happened, so the times run
    /// back from the anchor and the whole set stays in the past.
    /// </remarks>
    private static List<InterviewSlot> AddInterviewSlots(
        DataContext context,
        Interview interview,
        DateTime anchor,
        bool forward,
        int durationMinutes,
        Func<double> rng)
    {
        var count = ProposeSlotMin + (int)(rng() * (ProposeSlotMax - ProposeSlotMin + 1));
        var slots = new List<InterviewSlot>();
        var day = anchor.Date;

        for (var i = 0; i < count; i++)
        {
            if (i > 0)
            {
                var step = 1 + Math.Floor(rng() * 3);
                day = day.AddDays(forward ? step : -step);
            }

            var slot = new InterviewSlot
            {
                InterviewId = interview.Id,
                ProposedStart = day
                    .AddHours(8 + Math.Floor(rng() * 9))
                    .AddMinutes(rng() < 0.5 ? 0 : 30),
                DurationMinutes = durationMinutes,
                IsSelected = false,
            };

            context.InterviewSlot.Add(slot);
            slots.Add(slot);
        }

        return slots;
    }

    /// <summary>
    /// Where an open interview round has got to. Every state is reachable, including the two
    /// nobody enjoys: a board that has never recorded a no-show or a cancellation is a board
    /// nobody has used.
    /// </summary>
    private static InterviewStatusConstants DrawInterviewStatus(Func<double> rng)
    {
        var draw = rng();
        return draw switch
        {
            < 0.24 => InterviewStatusConstants.Proposed,
            < 0.50 => InterviewStatusConstants.Confirmed,
            < 0.60 => InterviewStatusConstants.Declined,
            < 0.70 => InterviewStatusConstants.Rescheduled,
            < 0.88 => InterviewStatusConstants.Completed,
            < 0.95 => InterviewStatusConstants.Cancelled,
            _ => InterviewStatusConstants.NoShow,
        };
    }

    /// <summary>
    /// Video first, because a locums interview is a call — the candidate is three states away,
    /// which is the whole premise of the business. On-site rounds exist and are rare.
    /// </summary>
    private static InterviewModeConstants DrawInterviewMode(Func<double> rng)
    {
        var draw = rng();
        return draw switch
        {
            < 0.32 => InterviewModeConstants.Phone,
            < 0.85 => InterviewModeConstants.Video,
            _ => InterviewModeConstants.OnSite,
        };
    }

    /// <summary>
    /// The offers on an application that reached the offer stage, and the moment one of them was
    /// accepted if one was.
    /// </summary>
    /// <remarks>
    /// A hired application carries exactly one <see cref="OfferStatusConstants.Accepted"/> offer, because
    /// accepting an offer is what made it hired — see <c>OfferService.Accept</c>. Some of them
    /// carry a declined offer in front of it: a revised offer is a new row rather than an edit to
    /// the old one, and this is the only place that history shows up in the demo. Everything else
    /// is drawn across the remaining states, so the facility's offer list is not five copies of
    /// one word.
    /// </remarks>
    private static (int Count, DateTime? AcceptedAt) AddOffers(
        DataContext context,
        JobApplication application,
        Job job,
        DateTime appliedAt,
        JobApplicationStatusConstants stage,
        FacilityUser[] writers,
        Func<double> rng)
    {
        var createdBy = writers.Length == 0 ? (Guid?)null : Pick(rng, writers).Id;
        var earliest = appliedAt.AddDays(1);

        if (stage != JobApplicationStatusConstants.Hired)
        {
            AddOffer(context, application, job, earliest, DrawOpenOfferStatus(rng), createdBy, rng);
            return (1, null);
        }

        var count = 1;
        if (rng() < 0.25)
        {
            AddOffer(context, application, job, earliest, OfferStatusConstants.Declined, createdBy, rng);
            count++;
        }

        var acceptedAt = AddOffer(context, application, job, earliest, OfferStatusConstants.Accepted, createdBy, rng);
        return (count, acceptedAt);
    }

    /// <summary>
    /// An offer on an application that has not been hired: everything except
    /// <see cref="OfferStatusConstants.Accepted"/>, which would contradict the stage the application is
    /// sitting at.
    /// </summary>
    private static OfferStatusConstants DrawOpenOfferStatus(Func<double> rng)
    {
        var draw = rng();
        return draw switch
        {
            < 0.14 => OfferStatusConstants.Draft,
            < 0.58 => OfferStatusConstants.Extended,
            < 0.78 => OfferStatusConstants.Declined,
            < 0.90 => OfferStatusConstants.Rescinded,
            _ => OfferStatusConstants.Expired,
        };
    }

    /// <summary>
    /// Writes one offer and returns when the clinician answered it, if they did.
    /// </summary>
    /// <remarks>
    /// The dates run backwards from the base date rather than forwards from the application,
    /// because what a demo needs from an offer is its relationship to <i>now</i> — a live one
    /// expiring on Friday, a lapsed one that ran out a fortnight ago — and then forwards again by
    /// <see cref="NotBefore"/> so it can never precede the application it was made on.
    /// </remarks>
    private static DateTime? AddOffer(
        DataContext context,
        JobApplication application,
        Job job,
        DateTime earliest,
        OfferStatusConstants status,
        Guid? createdBy,
        Func<double> rng)
    {
        var extendedDaysAgo = status switch
        {
            OfferStatusConstants.Extended => 1 + rng() * 5,
            OfferStatusConstants.Expired => 14 + rng() * 18,
            OfferStatusConstants.Rescinded => 10 + rng() * 18,
            _ => 6 + rng() * 20,
        };

        var extendedAt = NotBefore(_base.AddDays(-extendedDaysAgo), earliest);
        var respondedAt = CapAtBase(extendedAt.AddDays(1 + rng() * 5));
        var isDraft = status == OfferStatusConstants.Draft;
        var isAnswered = status is OfferStatusConstants.Accepted or OfferStatusConstants.Declined;

        // An expired offer's deadline is in the past by definition. The cap matters for the handful
        // of applications that arrived days ago: without it the clamp above can push an offer's
        // whole life forward past the base date and leave a row that says "expired" with a deadline
        // next week, which is precisely the contradiction OfferService computes its way around.
        var expiresOn = extendedAt.AddDays(status == OfferStatusConstants.Expired ? 7 + Math.Floor(rng() * 4) : 7 + Math.Floor(rng() * 8));
        if (status == OfferStatusConstants.Expired) expiresOn = CapAtBase(expiresOn);

        var (unit, value) = OfferedCompensation(rng, job);

        var offer = new Offer
        {
            JobApplicationId = application.Id,
            Status = status,
            CompValue = value,
            CompUnit = unit,
            StartDate = job.StartDate,
            // Zero weeks is how a permanent posting says "not a fixed term"; the offer's column is
            // nullable and says the same thing with a null.
            DurationWeeks = job.DurationWeeks > 0 ? job.DurationWeeks : (int?)null,
            HoursPerWeek = job.HoursPerWeek,
            ExpiresOn = isDraft ? null : (DateTime?)expiresOn,
            Terms = Pick(rng, _offerTermsBank),
            ClinicianResponseNote = isAnswered && rng() < 0.6 ? Pick(rng, _offerResponseNotes) : null,
            // A draft has not been sent, so it has no extended timestamp — that stamp is what
            // leaving Draft means.
            ExtendedTimestamp = isDraft ? null : (DateTime?)extendedAt,
            RespondedTimestamp = isAnswered ? respondedAt : (DateTime?)null,
            CreatedByFacilityUserId = createdBy,
            StatusChangedTimestamp = status switch
            {
                OfferStatusConstants.Accepted or OfferStatusConstants.Declined => respondedAt,
                OfferStatusConstants.Rescinded => CapAtBase(extendedAt.AddDays(2 + rng() * 6)),
                OfferStatusConstants.Expired => expiresOn,
                _ => extendedAt,
            },
        };

        context.Offer.Add(offer);
        context.Entry(offer).Property(nameof(Offer.CreatedTimestamp)).CurrentValue = extendedAt;

        return status == OfferStatusConstants.Accepted ? respondedAt : null;
    }

    /// <summary>
    /// What the offer names, drawn from inside the posting's own advertised band.
    /// </summary>
    /// <remarks>
    /// A posting advertises a range and an offer names a number — that is the whole reason
    /// <c>Offer.CompValue</c> has no <c>CompValueMax</c> beside it. Rounding follows the unit
    /// because that is how the industry quotes: to the nearest $5 an hour, $50 a day, $100 a week
    /// and $5,000 a year. An unrounded $2,437 a week is a number no facility has ever offered.
    /// </remarks>
    private static (CompUnitConstants Unit, decimal Value) OfferedCompensation(Func<double> rng, Job job)
    {
        var low = job.CompValue;
        var high = job.CompValueMax ?? job.CompValue;
        var value = low + (decimal)rng() * (high - low);

        var rounded = job.CompUnit switch
        {
            CompUnitConstants.Hour => Math.Round(value / 5m) * 5m,
            CompUnitConstants.Day => Math.Round(value / 50m) * 50m,
            CompUnitConstants.Week => Math.Round(value / 100m) * 100m,
            _ => Math.Round(value / 5000m) * 5000m,
        };

        return (job.CompUnit, Math.Max(rounded, 1m));
    }

    private static void AddConversation(
        DataContext context,
        Job job,
        Party clinicianParty,
        Party facilityParty,
        string openingMessage,
        DateTime startedAt,
        Func<double> rng)
    {
        var subject = $"{job.Title} ({job.ReferenceId})";
        if (subject.Length > Conversation.MaxLengthValues.Subject)
            subject = subject[..Conversation.MaxLengthValues.Subject];

        var replied = rng() < 0.7;
        var replyAt = startedAt.AddHours(3 + rng() * 40);
        var lastAt = replied ? replyAt : startedAt;
        var reply = Pick(rng, _recruiterReplyTemplates);

        var conversation = new Conversation
        {
            Subject = subject,
            JobId = job.Id,
            LastMessageTimestamp = lastAt,
            LastMessagePreview = Preview(replied ? reply : openingMessage),
        };
        context.Conversation.Add(conversation);

        context.ConversationParticipant.Add(new ConversationParticipant
        {
            ConversationId = conversation.Id,
            PartyId = clinicianParty.Id,
            // Read up to their own message; a reply arriving after it is what shows as unread.
            LastReadTimestamp = startedAt,
        });

        context.ConversationParticipant.Add(new ConversationParticipant
        {
            ConversationId = conversation.Id,
            PartyId = facilityParty.Id,
            // Some threads are left unread on the facility side on purpose, so the Messages badge
            // has a number in it on a fresh demo.
            LastReadTimestamp = rng() < 0.55 ? lastAt : null,
        });

        context.Message.Add(new Message
        {
            ConversationId = conversation.Id,
            SenderPartyId = clinicianParty.Id,
            Body = openingMessage,
            SentTimestamp = startedAt,
        });

        if (replied)
        {
            context.Message.Add(new Message
            {
                ConversationId = conversation.Id,
                SenderPartyId = facilityParty.Id,
                Body = reply,
                SentTimestamp = replyAt,
            });
        }
    }

    /// <summary>
    /// A couple of saved searches for the first third of clinicians. Without these the saved-search
    /// screen opens empty on a fresh database, which is the same "reads as broken rather than new"
    /// problem the rest of the activity layer exists to solve.
    /// </summary>
    private static void AddSavedSearches(
        DataContext context,
        List<Clinician> clinicians,
        List<Specialty> specialties,
        Dictionary<string, State> states,
        Func<double> rng)
    {
        if (context.SavedSearch.Any()) return;

        var jobStates = TaxonomyData.States.Where(x => x.IsJobLocation).ToArray();

        foreach (var clinician in clinicians.Take(clinicians.Count / 3))
        {
            var searches = 1 + (int)(rng() * 2);
            for (var i = 0; i < searches; i++)
            {
                var specialty = clinician.SpecialtyId is { } specialtyId
                    ? specialties.First(x => x.Id == specialtyId)
                    : Pick(rng, specialties.ToArray());
                var stateSeed = Pick(rng, jobStates);
                var state = states[stateSeed.Abbr];

                context.SavedSearch.Add(new SavedSearch
                {
                    ClinicianId = clinician.Id,
                    Name = $"{specialty.Name} in {stateSeed.Name}",
                    QueryJson =
                        $"{{\"specialtyFilter\":[\"{specialty.Id}\"],\"stateFilter\":[\"{state.Id}\"]}}",
                    AlertsEnabled = rng() < 0.75,
                    // Backdated so the badge has a number in it on a fresh seed.
                    LastMatchTimestamp = _base.AddDays(-(7 + rng() * 21)),
                });
            }
        }

        context.SaveChanges();
    }

    // ------------------------------------------------------------------- templates and credentials

    /// <summary>
    /// A few reusable posting skeletons for about half the facilities.
    /// </summary>
    /// <remarks>
    /// <b>Deliberately not every facility.</b> A template list that is never empty teaches nobody
    /// what an empty one looks like, and the empty state — with whatever it says about creating a
    /// first template — is the screen a real facility sees on their first day and the one most
    /// likely to be wrong. Roughly one template in twelve is soft-deleted for the same reason: the
    /// list filters those out, and a filter no seeded row exercises is a filter nobody has tested.
    /// </remarks>
    private static void AddJobTemplates(
        DataContext context,
        List<Facility> facilities,
        Dictionary<string, Discipline> disciplines,
        Dictionary<string, State> states,
        List<Specialty> specialties,
        Dictionary<string, JobType> jobTypes,
        List<FacilityUser> facilityUsers,
        Func<double> rng,
        ILogger? logger)
    {
        if (context.JobTemplate.Any()) return;

        var statesById = states.Values.ToDictionary(x => x.Id);
        var citiesByAbbr = TaxonomyData.States.ToDictionary(x => x.Abbr, x => x.Cities);
        var seedBySlug = TaxonomyData.Specialties.ToDictionary(x => x.Slug);
        var writersByFacility = JobWritersByFacility(facilityUsers);

        // The same pool AddClinicians draws from: a template for a specialty with almost no
        // postings is a template for work this facility does not staff.
        var specialtyPool = specialties.Where(x => x.DemandWeight >= 4).ToArray();
        if (specialtyPool.Length == 0) specialtyPool = specialties.ToArray();

        var locum = jobTypes["Locum Tenens"];
        var permanent = jobTypes["Permanent"];
        var total = 0;

        foreach (var facility in facilities)
        {
            if (rng() >= FacilitiesWithTemplatesShare) continue;
            if (facility.StateId is null) continue;

            var state = statesById[facility.StateId.Value];
            var writers = writersByFacility.GetValueOrDefault(facility.Id, []);
            var count = 1 + (int)(rng() * MaxTemplatesPerFacility);

            for (var i = 0; i < count; i++)
            {
                var specialty = Pick(rng, specialtyPool);
                var seed = seedBySlug[specialty.Slug];
                var discipline = disciplines[seed.DisciplineCode];
                var jobTypeIsLocum = rng() < 0.78;
                var jobType = jobTypeIsLocum ? locum : permanent;
                var city = Pick(rng, citiesByAbbr[state.Abbr]);
                var durationWeeks = jobTypeIsLocum ? 4 + (int)(rng() * 44) : 0;
                // Taken from the main generator and not used, as in AddJobs: the template's ZIP is a real one chosen
                // from a generator of its own, and the draws after this one must not move.
                var templatePin = SeededCoordinates(rng, state.Abbr);
                var zip = PlaceAtRealZip($"{facility.Slug}#template{i}", state.Abbr, city, templatePin).Zip;

                var band = CompensationBand(seed.DisciplineCode, seed.DemandWeight, seed.Flags);
                var (compUnit, compValue, compValueMax) = BuildCompensation(rng, band, jobTypeIsLocum, seed.DisciplineCode);
                // A single-state template is scaled like a posting in that state, so a job made from it agrees (no draw).
                (compValue, compValueMax) = ScaleSeededPay(compUnit, compValue, compValueMax, state.Abbr, seed.DisciplineCode, specialty.Slug);

                var credential = discipline.Code == "Physician" ? "Physician" : discipline.Code;
                var shift = Pick(rng, _shifts);

                // A template a facility reuses across its sites carries no state, and the posting
                // supplies one — CreateJobFromTemplateModel requires it in that case. Seeding a few
                // of them is what makes that branch reachable in a demo.
                var isMultiSite = rng() < 0.15;

                // Long-tailed: a facility's night-cover template gets used every rotation and the
                // rest were written once. A flat count would say every template is equally useful,
                // which is the one thing a use count exists to disprove.
                var useCount = (int)Math.Round(Math.Pow(rng(), 2.2) * 24);

                var template = new JobTemplate
                {
                    FacilityId = facility.Id,
                    Name = Truncate(
                        $"{specialty.Name} {credential} — {(jobTypeIsLocum ? $"{durationWeeks} week locums" : "permanent")}, {shift}",
                        JobTemplate.MaxLengthValues.Name),
                    Title = Truncate(
                        BuildTitle(rng, specialty.Name, discipline, city, state, jobTypeIsLocum, isTelehealth: false),
                        JobTemplate.MaxLengthValues.Title),
                    Summary = Truncate(
                        $"{specialty.Name} · {discipline.Name} · {(isMultiSite ? state.Name : $"{city}, {state.Abbr}")} · {jobType.Name}",
                        JobTemplate.MaxLengthValues.Summary),
                    DisciplineId = discipline.Id,
                    SpecialtyId = specialty.Id,
                    JobTypeId = jobType.Id,
                    StateId = isMultiSite ? null : (Guid?)state.Id,
                    City = isMultiSite ? null : city,
                    Zip = isMultiSite ? null : zip,
                    Setting = facility.Setting,
                    DurationWeeks = jobTypeIsLocum ? durationWeeks : (int?)null,
                    HoursPerWeek = Pick(rng, _hoursPerWeek),
                    Shift = shift,
                    Call = Pick(rng, _calls),
                    CompUnit = compUnit,
                    CompValue = compValue,
                    CompValueMax = compValueMax,
                    IsTelehealth = false,
                    IsBoardCertificationRequired = rng() < 0.72,
                    Requirements = PickN(rng, _requirementBank, 4 + (int)(rng() * 3)),
                    Highlights = PickN(rng, _highlightBank, 3 + (int)(rng() * 3)),
                    // No start date: the template is the part that does not change between two runs
                    // of the same assignment, and the date is the part that does.
                    Description = BuildDescription(
                        facility.Name, facility.Setting!, city, state.Name, specialty.Name, discipline.LongName, null, jobTypeIsLocum),
                    CreatedByFacilityUserId = writers.Length == 0 ? null : (Guid?)Pick(rng, writers).Id,
                    UseCount = useCount,
                    LastUsedTimestamp = useCount > 0 ? _base.AddDays(-Math.Floor(rng() * 120)) : (DateTime?)null,
                    IsDeleted = rng() < 0.08,
                };

                context.JobTemplate.Add(template);
                total++;
            }
        }

        context.SaveChanges();
        logger?.LogInformation("Seeded {Total} job templates", total);
    }

    /// <summary>
    /// The resume behind the "Current resume" check in <c>ProfileCompleteness</c> — the only thing
    /// this seeder writes to <see cref="ClinicianDocument"/>. Worth 14 of the meter's 100 points,
    /// counted by <c>ProfileCompleteness.LoadCounts</c> as any row with
    /// <c>DocumentType == Resume</c> and <c>IsCurrent</c>. The API never reads a seeded document's
    /// bytes back out except to hand them to a download request, so every seeded resume uses the
    /// same fictitious, clearly-marked sample PDF (<c>Resources/Sample_Locum_Physician_Resume.pdf</c>,
    /// embedded in this assembly) rather than a per-clinician placeholder blob — a facility or
    /// clinician who opens or downloads a seeded resume sees a realistic, unmistakably-sample
    /// document instead of a one-line text stub.
    /// </summary>
    /// <remarks>
    /// <para>
    /// About three in four clinicians get one, drawn independently of
    /// <see cref="AddClinicianCredentials"/>'s own per-clinician draw — a clinician with a resume
    /// on file and no verified licenses, and one with verified licenses and no resume, both have to
    /// exist, or the meter would just be reporting one underlying "engaged" bit under four
    /// different labels instead of four independent ones.
    /// </para>
    /// <para>
    /// <b>None of these are linked to a parse.</b> Every row <see cref="AddClinicianCredentials"/>
    /// writes carries <c>AutoGenerated = false</c> — the clinician-maintained projection, not a
    /// parser's output — so this method leaves <c>ClinicianStateLicense.ClinicianDocumentId</c> and
    /// <c>ClinicianReference.ClinicianDocumentId</c> alone rather than backfilling them onto a
    /// seeded document; doing that would assert a parse this database has no corresponding
    /// <c>AutoGenerated = true</c> rows for. A minority of the documents still get
    /// <c>IsParsed = true</c> with a zero <c>ParsedItemCount</c>, which is the honest shape of a
    /// resume the parser could open but found nothing structured on — not the same claim as a row
    /// the parse actually populated.
    /// </para>
    /// </remarks>
    private static void AddClinicianDocuments(DataContext context, List<Clinician> clinicians, Func<double> rng, ILogger? logger)
    {
        if (context.ClinicianDocument.Any()) return;

        var total = 0;

        foreach (var clinician in clinicians)
        {
            // A resume on file is its own independent signal — see the remarks above — so this
            // draw is deliberately unrelated to whether the clinician has any licenses at all.
            if (rng() >= 0.75) continue;

            // Every clinician who has a resume on file gets the same fictitious, clearly-marked
            // sample resume — a real PDF, not a placeholder blob, so downloading it from the
            // facility or clinician side looks like a genuine upload.
            const string extension = ".pdf";
            const string contentType = "application/pdf";
            var fileName = Truncate(
                $"{clinician.LastName}_{clinician.FirstName}_Resume{extension}".Replace(" ", ""),
                ClinicianDocument.MaxLengthValues.FileName);
            var content = _sampleResumeBytes.Value;
            var uploadedAt = _base.AddDays(-(1 + Math.Floor(rng() * 400)));

            // Whether the parser was even asked to look, and — separately — whether it found
            // anything. A resume nobody has re-uploaded since signing up was never parsed at all;
            // one that was but reads as a scanned image or an unusual layout gets IsParsed = true
            // and nothing to show for it, which is a different, honest, failure shape.
            var wasParsed = rng() < 0.85;
            var parseFoundContent = wasParsed && rng() < 0.88;

            var document = new ClinicianDocument
            {
                ClinicianId = clinician.Id,
                DocumentType = DocumentTypeConstants.Resume,
                FileName = fileName,
                FileExtension = extension,
                ContentType = contentType,
                Content = content,
                ByteCount = content.LongLength,
                ContentHash = Convert.ToHexString(System.Security.Cryptography.MD5.HashData(content)).ToLowerInvariant(),
                IsCurrent = true,
                IsParsed = wasParsed,
                ParsedTimestamp = wasParsed ? uploadedAt.AddMinutes(1 + rng() * 4) : (DateTime?)null,
                ParserVersion = wasParsed ? "resume-parser@1.4.0" : null,
                UsedOcr = wasParsed && extension == ".pdf" && rng() < 0.1,
                ParseElapsedMilliseconds = wasParsed ? 400 + (int)(rng() * 2600) : (int?)null,
                ParsedItemCount = parseFoundContent ? 3 + (int)(rng() * 14) : 0,
                ParseWarnings = wasParsed && !parseFoundContent
                    ? new List<string> { "No structured sections detected" }
                    : null,
            };

            context.ClinicianDocument.Add(document);
            context.Entry(document).Property(nameof(ClinicianDocument.CreatedTimestamp)).CurrentValue = uploadedAt;
            total++;
        }

        context.SaveChanges();
        logger?.LogInformation("Seeded {Total} clinician resumes", total);
    }

    /// <summary>
    /// The licenses and references a clinician maintains themselves.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Every row here carries <c>AutoGenerated = false</c>. These two tables are both the
    /// parsed-resume projection and the clinician-maintained credential (see
    /// <see cref="ClinicianStateLicense"/>) — <see cref="AddClinicianDocuments"/> seeds resumes
    /// independently and does not link any of them here, so every row this method writes stays the
    /// clinician-typed half of that pair, never the parsed one.
    /// </para>
    /// <para>
    /// <b>Verification is drawn once per clinician, not once per license.</b> That is what spreads
    /// the profile-completeness meter across the population instead of parking everyone on the same
    /// number: someone who has been through credentialing has most of their licenses verified and
    /// their referees answering, and someone who signed up last week has neither. Drawing per row
    /// would give almost every clinician at least one verified license and one responded reference,
    /// which is the same thing as giving them all the same score.
    /// </para>
    /// </remarks>
    private static void AddClinicianCredentials(
        DataContext context,
        List<Clinician> clinicians,
        Dictionary<string, State> states,
        Dictionary<string, Discipline> disciplines,
        List<Specialty> specialties,
        Func<double> rng,
        ILogger? logger)
    {
        if (context.ClinicianStateLicense.Any() || context.ClinicianReference.Any()) return;

        var stateNamesByAbbr = TaxonomyData.States.ToDictionary(x => x.Abbr, x => x.Name);
        var licenseTotal = 0;
        var referenceTotal = 0;

        foreach (var clinician in clinicians)
        {
            // A License Planner demo account gets its profile (credential, home state, licensed
            // states) set before anything below reads it. See MockDataSeeder.LicensingDemo.cs.
            var demo = _licensePlannerDemos.FirstOrDefault(x => x.Email == clinician.Email);
            if (demo is not null)
                ApplyLicensePlannerDemoProfile(context, clinician, demo, states, disciplines, specialties);

            // The sparse third of the population has no professional block at all, and that is the
            // point of them — the "complete your profile" nudge needs profiles that are not
            // complete. Their credentials stay empty too.
            var abbrs = clinician.LicensedStateAbbrs;
            if (abbrs is not { Count: > 0 }) continue;

            var credentialingDraw = rng();
            var verifiedShare = credentialingDraw < 0.30 ? 0.0 : credentialingDraw < 0.55 ? 0.5 : 0.9;
            var hasRespondedReferee = rng() < 0.55;

            var sortOrder = 0;
            var generatedLicenses = new List<ClinicianStateLicense>();
            foreach (var abbr in abbrs)
            {
                var isExpired = rng() < 0.08;
                var isRejected = !isExpired && rng() < 0.04;
                var isVerified = !isExpired && !isRejected && rng() < verifiedShare;
                var licenseState = states.GetValueOrDefault(abbr);

                var status = isExpired
                    ? LicenseStatusConstants.Expired
                    : isRejected
                        ? LicenseStatusConstants.Rejected
                        : isVerified
                            ? LicenseStatusConstants.Verified
                            : LicenseStatusConstants.Unverified;

                var license = new ClinicianStateLicense
                {
                    ClinicianId = clinician.Id,
                    AutoGenerated = false,
                    SortOrder = sortOrder++,
                    StateName = stateNamesByAbbr.GetValueOrDefault(abbr, abbr),
                    StateId = licenseState?.Id,
                    // A row the clinician typed knows which credential the license is held under;
                    // a parsed one does not, which is why the column is nullable.
                    DisciplineId = clinician.DisciplineId,
                    LicenseNumber = $"{abbr}{100000 + (int)(rng() * 899999)}",
                    StartDate = _base.AddDays(-(365 + Math.Floor(rng() * 3300))),
                    // An expired license expired; everything else has a year or more left. The
                    // difference matters beyond the status column, because profile completeness
                    // re-applies the expiry rule on read and will not count a license stored as
                    // verified that has since lapsed.
                    ExpireDate = isExpired
                        ? _base.AddDays(-(10 + Math.Floor(rng() * 300)))
                        : _base.AddDays(120 + Math.Floor(rng() * 900)),
                    IsActive = status is not (LicenseStatusConstants.Expired or LicenseStatusConstants.Rejected),
                    IsTraining = rng() < 0.05,
                    // A property of the individual license rather than of the state — a clinician
                    // can hold a compact privilege in one state and a single-state license in
                    // another.
                    IsCompact = rng() < 0.33,
                    Status = status,
                    VerifiedTimestamp = isVerified ? _base.AddDays(-(5 + Math.Floor(rng() * 400))) : (DateTime?)null,
                };

                context.ClinicianStateLicense.Add(license);
                generatedLicenses.Add(license);
                licenseTotal++;
            }

            // A demo account still runs the random draw above (so the generator is consumed the same
            // way for it as for anyone else); this then swaps its random licenses for the
            // hand-picked mix. They have not been saved yet, so removing them just detaches them.
            if (demo is not null)
            {
                context.ClinicianStateLicense.RemoveRange(generatedLicenses);
                var demoLicenses = BuildLicensePlannerDemoLicenses(clinician, demo, states, disciplines);
                context.ClinicianStateLicense.AddRange(demoLicenses);
                licenseTotal += demoLicenses.Count - generatedLicenses.Count;
            }

            var referees = rng() < 0.25 ? 0 : 1 + (int)(rng() * 3);
            for (var i = 0; i < referees; i++)
            {
                var firstName = Pick(rng, _firstNames);
                var lastName = Pick(rng, _lastNames);
                var organization = $"{Pick(rng, _facilityPrefixes)} {Pick(rng, _facilityTypes)}";
                var status = DrawReferenceStatus(rng, hasRespondedReferee);
                var requestedAt = _base.AddDays(-(3 + Math.Floor(rng() * 90)));

                context.ClinicianReference.Add(new ClinicianReference
                {
                    ClinicianId = clinician.Id,
                    AutoGenerated = false,
                    SortOrder = i,
                    FormattedName = $"{firstName} {lastName}",
                    Position = Pick(rng, _referencePositions),
                    // What the referee was to this clinician, which is the question a facility is
                    // actually asking. Position is the referee's own job title.
                    Relationship = Pick(rng, _referenceRelationships),
                    Organization = organization,
                    Email = $"{firstName}.{lastName}@{SeoSlug.From(organization)}.org".ToLowerInvariant(),
                    Phone = $"({200 + (int)(rng() * 700)}) {200 + (int)(rng() * 700)}-{1000 + (int)(rng() * 8999)}",
                    Location = $"{clinician.City}, {abbrs[0]}",
                    Text = status == ReferenceStatusConstants.Responded ? Pick(rng, _referenceNotes) : null,
                    Status = status,
                    RequestedTimestamp = status == ReferenceStatusConstants.Pending ? null : (DateTime?)requestedAt,
                    RespondedTimestamp = status is ReferenceStatusConstants.Responded or ReferenceStatusConstants.Declined
                        ? CapAtBase(requestedAt.AddDays(1 + rng() * 12))
                        : (DateTime?)null,
                });

                referenceTotal++;
            }
        }

        context.SaveChanges();
        logger?.LogInformation(
            "Seeded {Licenses} clinician-maintained licenses and {References} references",
            licenseTotal, referenceTotal);
    }

    /// <summary>
    /// How far one referee got. A clinician whose referees are not answering never draws
    /// <see cref="ReferenceStatusConstants.Responded"/> at all, which is what keeps the ten points that
    /// status is worth from landing on everybody.
    /// </summary>
    private static ReferenceStatusConstants DrawReferenceStatus(Func<double> rng, bool hasRespondedReferee)
    {
        var draw = rng();

        if (!hasRespondedReferee)
        {
            return draw switch
            {
                < 0.55 => ReferenceStatusConstants.Pending,
                < 0.90 => ReferenceStatusConstants.Contacted,
                _ => ReferenceStatusConstants.Declined,
            };
        }

        return draw switch
        {
            < 0.14 => ReferenceStatusConstants.Pending,
            < 0.32 => ReferenceStatusConstants.Contacted,
            < 0.92 => ReferenceStatusConstants.Responded,
            _ => ReferenceStatusConstants.Declined,
        };
    }

    /// <summary>
    /// A registered browser for the first handful of accounts of each type, so the notification
    /// seam has real recipients to resolve rather than an empty list on every dispatch.
    /// </summary>
    /// <remarks>
    /// Every one of them is <see cref="DevicePlatformConstants.Web"/>: this repo has no mobile app, and a
    /// seeded APNs registration would be a token for a client that does not exist. The token itself
    /// is a digest of the account's own email — a real one comes from the push transport, and a
    /// digest is the right shape and the right length without a <c>Guid.NewGuid()</c> anywhere near
    /// a seeding path.
    /// </remarks>
    private static void AddDeviceTokens(
        DataContext context,
        List<Clinician> clinicians,
        List<FacilityUser> facilityUsers,
        Func<double> rng)
    {
        if (context.DeviceToken.Any()) return;

        foreach (var clinician in clinicians.Take(ClinicianDeviceCount))
        {
            var devices = 1 + (int)(rng() * 2);
            for (var i = 0; i < devices; i++)
                context.DeviceToken.Add(BuildDeviceToken(clinician.Email, i, clinician.Id, null, rng));
        }

        // Only seats that have accepted: an invited seat has never opened the site, so it cannot
        // have registered a browser.
        foreach (var user in facilityUsers.Where(x => x.IsActive).Take(FacilityUserDeviceCount))
        {
            var devices = 1 + (int)(rng() * 2);
            for (var i = 0; i < devices; i++)
                context.DeviceToken.Add(BuildDeviceToken(user.Email, i, null, user.Id, rng));
        }

        context.SaveChanges();
    }

    private static DeviceToken BuildDeviceToken(
        string email,
        int index,
        Guid? clinicianId,
        Guid? facilityUserId,
        Func<double> rng)
        => new()
        {
            ClinicianId = clinicianId,
            FacilityUserId = facilityUserId,
            Token = SecureToken.Hash($"seeded-device-{email}-{index}"),
            Platform = DevicePlatformConstants.Web,
            DeviceName = Pick(rng, _deviceNames),
            LastSeenTimestamp = _base.AddDays(-Math.Floor(rng() * 21)),
            // A few are left inactive: the transport reported the token gone and
            // DeviceTokenService cleared the flag rather than deleting the row, so a later
            // re-registration of the same token is an update instead of a unique-index violation.
            IsActive = rng() >= 0.12,
        };

    // --------------------------------------------------------------------------------- helpers

    private static string Truncate(string value, int maxLength)
        => value.Length <= maxLength ? value : value[..maxLength];

    private static string Preview(string body)
    {
        var flattened = body.Replace("\r", " ").Replace("\n", " ").Trim();
        while (flattened.Contains("  ")) flattened = flattened.Replace("  ", " ");
        return flattened.Length <= Conversation.MaxLengthValues.LastMessagePreview
            ? flattened
            : flattened[..Conversation.MaxLengthValues.LastMessagePreview];
    }

    private static string UniqueSlug(string baseSlug, IEnumerable<string> existing)
    {
        var taken = existing.ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!taken.Contains(baseSlug)) return baseSlug;

        var suffix = 2;
        while (taken.Contains($"{baseSlug}-{suffix}")) suffix++;
        return $"{baseSlug}-{suffix}";
    }

    private static T Pick<T>(Func<double> rng, T[] array)
        => array[Math.Min(array.Length - 1, (int)Math.Floor(rng() * array.Length))];

    private static List<T> PickN<T>(Func<double> rng, T[] array, int count)
    {
        var copy = array.ToList();
        var output = new List<T>();
        for (var i = 0; i < count && copy.Count > 0; i++)
        {
            var idx = Math.Min(copy.Count - 1, (int)Math.Floor(rng() * copy.Count));
            output.Add(copy[idx]);
            copy.RemoveAt(idx);
        }
        return output;
    }

    /// <summary>
    /// A small, fast, seeded PRNG. Deliberately not <see cref="Random"/>: this has to produce the
    /// same sequence on every runtime and every machine, and <see cref="Random"/>'s algorithm is
    /// explicitly not guaranteed to be stable across .NET versions.
    /// </summary>
    private static Func<double> Mulberry32(int seed)
    {
        var a = (uint)seed;
        return () =>
        {
            a += 0x6d2b79f5u;
            var t = a;
            t = (t ^ (t >> 15)) * (t | 1u);
            t ^= t + (t ^ (t >> 7)) * (t | 61u);
            return ((t ^ (t >> 14)) >>> 0) / 4294967296.0;
        };
    }

    // ------------------------------------------------------------------------- seat roles and geo

    /// <summary>
    /// Every seat role, in the order the showcase facility hands them out — the first seat at any
    /// facility is its <see cref="FacilityUserRoleConstants.Admin"/>.
    /// </summary>
    private static readonly FacilityUserRoleConstants[] _seatRoles =
    [
        FacilityUserRoleConstants.Admin,
        FacilityUserRoleConstants.Recruiter,
        FacilityUserRoleConstants.HiringManager,
        FacilityUserRoleConstants.Viewer,
    ];

    /// <summary>
    /// What an invited seat gets. Recruiter appears twice because most invited seats are
    /// recruiters — it is the default the invitation form offers, and a demo where read-only
    /// viewers are as common as recruiters misrepresents how these accounts are actually used.
    /// </summary>
    private static readonly FacilityUserRoleConstants[] _invitedSeatRoles =
    [
        FacilityUserRoleConstants.Recruiter,
        FacilityUserRoleConstants.Recruiter,
        FacilityUserRoleConstants.HiringManager,
        FacilityUserRoleConstants.Viewer,
    ];

    /// <summary>
    /// A rough center point and a ZIP prefix for one state.
    /// </summary>
    /// <remarks>
    /// Hand-written, to one decimal place, and good for nothing except putting a posting somewhere
    /// inside the right state — see <see cref="SeededCoordinates"/>. The real coordinates of a real
    /// posting come from the GeoLocation ApiGateway on every write; these exist because the seeder
    /// has no network and has to produce the same database twice.
    /// </remarks>
    private sealed record StateGeoSeed(double Latitude, double Longitude, int ZipPrefix);

    private static readonly StateGeoSeed _nationalGeoSeed = new(39.8, -98.6, 660);

    private static readonly Dictionary<string, StateGeoSeed> _stateGeoSeeds = new(StringComparer.OrdinalIgnoreCase)
    {
        ["AL"] = new(32.8, -86.8, 350),
        ["AK"] = new(64.0, -152.0, 995),
        ["AZ"] = new(34.3, -111.7, 850),
        ["AR"] = new(34.9, -92.4, 720),
        ["CA"] = new(37.2, -119.5, 900),
        ["CO"] = new(39.0, -105.5, 802),
        ["CT"] = new(41.6, -72.7, 60),
        ["DE"] = new(39.0, -75.5, 199),
        ["DC"] = new(38.9, -77.0, 200),
        ["FL"] = new(28.5, -82.4, 330),
        ["GA"] = new(32.6, -83.4, 303),
        ["HI"] = new(20.8, -156.3, 968),
        ["ID"] = new(44.4, -114.6, 837),
        ["IL"] = new(40.0, -89.2, 606),
        ["IN"] = new(39.9, -86.3, 462),
        ["IA"] = new(42.0, -93.5, 503),
        ["KS"] = new(38.5, -98.4, 662),
        ["KY"] = new(37.5, -85.3, 402),
        ["LA"] = new(31.0, -92.0, 701),
        ["ME"] = new(45.4, -69.2, 40),
        ["MD"] = new(39.0, -76.8, 212),
        ["MA"] = new(42.3, -71.8, 21),
        ["MI"] = new(44.3, -85.4, 482),
        ["MN"] = new(46.3, -94.3, 554),
        ["MS"] = new(32.7, -89.7, 392),
        ["MO"] = new(38.4, -92.5, 631),
        ["MT"] = new(47.0, -109.6, 590),
        ["NE"] = new(41.5, -99.8, 681),
        ["NV"] = new(39.3, -116.6, 891),
        ["NH"] = new(43.7, -71.6, 32),
        ["NJ"] = new(40.2, -74.7, 70),
        ["NM"] = new(34.4, -106.1, 871),
        ["NY"] = new(42.9, -75.5, 100),
        ["NC"] = new(35.5, -79.4, 272),
        ["ND"] = new(47.4, -100.5, 581),
        ["OH"] = new(40.3, -82.8, 432),
        ["OK"] = new(35.6, -97.5, 731),
        ["OR"] = new(43.9, -120.6, 972),
        ["PA"] = new(40.9, -77.8, 191),
        ["RI"] = new(41.7, -71.5, 28),
        ["SC"] = new(33.9, -80.9, 292),
        ["SD"] = new(44.4, -100.2, 571),
        ["TN"] = new(35.8, -86.4, 372),
        ["TX"] = new(31.5, -99.3, 770),
        ["UT"] = new(39.3, -111.7, 841),
        ["VT"] = new(44.1, -72.7, 54),
        ["VA"] = new(37.5, -78.9, 232),
        ["WA"] = new(47.4, -120.4, 981),
        ["WV"] = new(38.6, -80.6, 250),
        ["WI"] = new(44.6, -89.7, 532),
        ["WY"] = new(43.0, -107.6, 820),

        // The taxonomy's non-job locations. Nothing seeds a posting into one of these — AddJobs
        // reaches a state only through a facility, and facilities only sit in job locations — but
        // the table answers for every abbreviation it knows rather than silently falling back to
        // the middle of Kansas if that ever changes.
        ["PR"] = new(18.2, -66.4, 9),
        ["VI"] = new(18.3, -64.9, 8),
        ["GU"] = new(13.4, 144.8, 969),
        ["AS"] = new(-14.3, -170.7, 967),
        ["MP"] = new(15.2, 145.7, 969),
        ["AA"] = new(25.8, -80.2, 340),
        ["AE"] = new(50.1, 8.7, 90),
        ["AP"] = new(21.3, -157.9, 962),
    };

    // ------------------------------------------------------------------------------ pipeline prose
    //
    // These belong in MockDataSeeder.Content.cs with the rest of the strings a human reads, and
    // should move there. They are here only because that file was outside the change that added the
    // interview, offer and credential features.

    /// <summary>Thirty, forty-five or sixty minutes — the three lengths anyone books.</summary>
    private static readonly int[] _interviewDurations = [30, 45, 60];

    private static readonly string[] _interviewFacilityNotes =
    [
        "Panel: medical director plus the two rotating hospitalists. Keep it to case mix and call expectations.",
        "Second conversation — the first covered scheduling, so this one is credentialing timeline and start date.",
        "Chief is traveling, so the associate director is covering. Flag anything that needs the chief's sign-off.",
        "Wants to hear about EMR familiarity; the last two placements struggled with the transition.",
    ];

    private static readonly string[] _interviewDeclineNotes =
    [
        "Thank you — I have accepted an assignment elsewhere and would rather not hold your time.",
        "The commute is further than I can commit to for a thirteen-week block. Please keep me in mind for anything closer.",
        "None of these times work around my current rota, and I am not able to propose an alternative this month.",
    ];

    private static readonly string[] _offerTermsBank =
    [
        "Travel and lodging arranged and paid by the facility. Malpractice with tail coverage included. Credentialing begins on signature and typically completes in four to six weeks.",
        "Rate is inclusive of call as scheduled. Weekend coverage paid at the same rate. Mileage reimbursed at the federal rate for drives over fifty miles.",
        "Two weeks' notice on either side once the assignment begins. Extension to be discussed at the midpoint, at the same rate.",
        "Licensure support provided, including expedited processing through the Interstate Medical Licensure Compact where it applies. Onboarding and EMR training are scheduled in the first week and paid.",
    ];

    private static readonly string[] _offerResponseNotes =
    [
        "Happy with the terms — please send the paperwork and the credentialing checklist.",
        "I can start a week later than proposed if that works; otherwise everything here is fine.",
        "Thank you for the offer. I have accepted a permanent role closer to home and am withdrawing.",
        "The rate is below what I can take for this commute. If there is room to revisit it I would reconsider.",
    ];

    // ---------------------------------------------------------------------------- credential prose

    // Every seeded resume is the same fictitious, clearly-marked sample PDF (see
    // AddClinicianDocuments) rather than a per-clinician placeholder blob, so a facility or
    // clinician who opens or downloads one sees a realistic document instead of a text stub.
    private static readonly Lazy<byte[]> _sampleResumeBytes = new(LoadSampleResumeBytes);

    private static byte[] LoadSampleResumeBytes()
    {
        const string resourceName = "Nullref.LocumTenens.MockData.Resources.Sample_Locum_Physician_Resume.pdf";
        var assembly = typeof(MockDataSeeder).Assembly;
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Embedded resource '{resourceName}' not found.");
        using var memoryStream = new MemoryStream();
        stream.CopyTo(memoryStream);
        return memoryStream.ToArray();
    }

    private static readonly string[] _referencePositions =
    [
        "Chief Medical Officer",
        "Medical Director",
        "Department Chair",
        "Chief of Anesthesia",
        "Director of Nursing",
        "Service Line Director",
        "Program Director",
        "Lead Hospitalist",
    ];

    private static readonly string[] _referenceRelationships =
    [
        "Direct supervisor",
        "Department chair during residency",
        "Attending on the same service",
        "Colleague on the same rota",
        "Credentialing contact at a previous assignment",
        "Supervising physician",
    ];

    private static readonly string[] _referenceNotes =
    [
        "Covered our service for three consecutive blocks. Reliable, unflappable on nights, and the nursing staff asked for them back.",
        "Worked alongside them for two years. Strong clinically, communicates well with families, and documents properly without being chased.",
        "Would take them again tomorrow. Turned up credentialed and ready, and needed no hand-holding on the EMR.",
    ];

    private static readonly string[] _deviceNames =
    [
        "Chrome on Windows",
        "Chrome on macOS",
        "Safari on macOS",
        "Edge on Windows",
        "Firefox on Windows",
        "Safari on iPad",
    ];
}
