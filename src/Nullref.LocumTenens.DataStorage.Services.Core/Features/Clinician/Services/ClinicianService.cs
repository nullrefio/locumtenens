using Nullref.Common.ModelBases.Exceptions;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Auth.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Auth.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Clinician.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Clinician.Utilities;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.ClinicianDocument.Utilities;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Job.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Job.Utilities;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Message.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Message.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.NpiCheck.Utilities;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Clinician.Services;

public interface IClinicianService
{
    [CommandMethod]
    Task<TokenResultModel> Register(RegisterClinicianModel model);
    [CommandMethod]
    Task<TokenResultModel> Login(LoginModel model);
    [QueryMethod]
    Task<ClinicianModel> GetProfile();
    [QueryMethod]
    Task<ClinicianPublicProfileModel> GetPublicProfile(string slug);
    [CommandMethod]
    Task<ClinicianModel> UpdateProfile(UpdateClinicianModel model);
    [CommandMethod]
    Task ChangePassword(ChangePasswordModel model);
    [QueryMethod]
    Task<ClinicianJobActionIdsModel> GetJobActionIds();
    [CommandMethod]
    Task SaveJob(Guid jobId);
    [CommandMethod]
    Task UnsaveJob(Guid jobId);
    [QueryMethod]
    Task<ListItemsModel<JobListModel>> GetSavedJobs();
    [CommandMethod]
    Task ApplyJob(Guid jobId, ApplyJobModel model);
    [CommandMethod]
    Task WithdrawApplication(Guid jobId);
}

/// <summary>
/// The clinician's own account and the actions they take on jobs: register, sign in, edit the
/// profile, save, apply, withdraw. Reading applications back — the list, the dashboard — lives on
/// <c>JobApplicationService</c> alongside the facility's side of the same table.
/// </summary>
/// <remarks>
/// Every method here is self-only. The clinician is <c>_userContextService.UserId</c>, taken from
/// the validated bearer token, and no method accepts a clinician id — the two exceptions are
/// <see cref="Register"/> and <see cref="Login"/>, which run before the request has a caller at
/// all and load the row by email through <see cref="LoadByEmail"/>.
/// </remarks>
[ScopedLifetime]
public class ClinicianService : ServiceBase, IClinicianService
{
    private readonly ITokenService _tokenService;
    private readonly IMessageService _messageService;

    public ClinicianService(
        IServiceConfiguration serviceConfiguration,
        ITokenService tokenService,
        IMessageService messageService)
        : base(serviceConfiguration)
    {
        _tokenService = tokenService.ThrowIfArgumentNull();
        _messageService = messageService.ThrowIfArgumentNull();
    }

    public async Task<TokenResultModel> Register(RegisterClinicianModel model)
    {
        model.Validate();

        var email = Normalize(model.Email);

        await _context.Clinician
            .AsNoTracking()
            .AnyAsync(x => x.Email == email)
            .ThrowIfExistsAsync("An account with that email address already exists.");

        var slug = await UniqueClinicianSlug(model.FirstName, model.LastName);

        var entity = new DbEntity.Clinician
        {
            FirstName = model.FirstName,
            LastName = model.LastName,
            Slug = slug,
            Email = email,
            PasswordHash = PasswordHasher.Hash(model.Password),
            DisciplineId = model.DisciplineId,
            SpecialtyId = model.SpecialtyId,
            StateId = model.StateId,
            PhoneMobile = model.PhoneMobile,
            IsOpenToWork = true,
            IsActive = true,
        };

        _context.Clinician.Add(entity);

        // A registered account gets its messaging identity up front. Seeded accounts are lazy
        // (see EnsureParty) because there are a hundred of them and most never message anyone.
        _context.Party.Add(new DbEntity.Party { ClinicianId = entity.Id });

        await _context.SaveChangesAsync();

        return IssueToken(entity);
    }

    public async Task<TokenResultModel> Login(LoginModel model)
    {
        model.Validate();

        var entity = await LoadByEmail(model.Email);

        // One failure message for "no such account" and "wrong password" alike: distinguishing
        // them turns the login form into an account-enumeration oracle.
        if (entity is null || !entity.IsActive || !PasswordHasher.Verify(model.Password, entity.PasswordHash))
            throw new UnauthorizedException();

        entity.LastLoginTimestamp = _dateService.CurrentDate;
        await _context.SaveChangesAsync();

        return IssueToken(entity);
    }

    public async Task<ClinicianModel> GetProfile()
    {
        return await _context.Clinician
            .AsNoTracking()
            .WithProfileIncludes()
            .FirstOrDefaultAsync(x => x.Id == _userContextService.UserId)
            .ThrowIfNotFoundAsync(nameof(_context.Clinician))
            .ReturnAsync(x => x.ToModel());
    }

    /// <summary>
    /// The public, unauthenticated read behind <c>/lt/{slug}</c>. Unlike every other method on
    /// this service, the caller is not <c>_userContextService.UserId</c> — there is no caller at
    /// all, which is exactly why the mapper it uses is deliberately narrower than
    /// <see cref="ClinicianModel"/>. A deactivated account 404s rather than rendering a dead
    /// page.
    /// </summary>
    public async Task<ClinicianPublicProfileModel> GetPublicProfile(string slug)
    {
        var normalized = (slug ?? string.Empty).Trim();

        var clinician = await _context.Clinician
            .AsNoTracking()
            .WithProfileIncludes()
            .FirstOrDefaultAsync(x => x.Slug == normalized && x.IsActive)
            .ThrowIfNotFoundAsync(nameof(_context.Clinician));

        var employment = await _context.ClinicianEmployment
            .AsNoTracking()
            .Where(x => x.ClinicianId == clinician.Id)
            .OrderBy(x => x.SortOrder)
            .ToListAsync();

        var education = await _context.ClinicianEducation
            .AsNoTracking()
            .Where(x => x.ClinicianId == clinician.Id)
            .OrderBy(x => x.SortOrder)
            .ToListAsync();

        var certifications = await _context.ClinicianCertification
            .AsNoTracking()
            .Where(x => x.ClinicianId == clinician.Id)
            .OrderBy(x => x.SortOrder)
            .ToListAsync();

        return clinician.ToPublicProfileModel(
            employment.Select(x => x.ToModel()).ToList(),
            education.Select(x => x.ToModel()).ToList(),
            certifications.ToModelList());
    }

    public async Task<ClinicianModel> UpdateProfile(UpdateClinicianModel model)
    {
        model.Validate();

        var entity = await _context.Clinician
            .FirstOrDefaultAsync(x => x.Id == _userContextService.UserId)
            .ThrowIfNotFoundAsync(nameof(_context.Clinician));

        var previousNpi = entity.NpiNumber;
        var previousLastName = entity.LastName;

        entity.FirstName = model.FirstName;
        entity.LastName = model.LastName;
        entity.City = model.City;
        entity.StateId = model.StateId;
        entity.PostalCode = model.PostalCode;
        entity.PhoneHome = model.PhoneHome;
        entity.PhoneMobile = model.PhoneMobile;
        entity.Headline = model.Headline;
        entity.DisciplineId = model.DisciplineId;
        entity.SpecialtyId = model.SpecialtyId;
        entity.YearsExperience = model.YearsExperience;
        entity.NpiNumber = model.NpiNumber;
        entity.ResumeSummary = model.ResumeSummary;
        entity.LinkedInUrl = model.LinkedInUrl;
        entity.AvailableFrom = model.AvailableFrom.ToDateTime();
        entity.IsOpenToWork = model.IsOpenToWork;

        // A stored NPI result is about one NPI and one last name; change either and it no longer applies.
        NpiCheckRules.ResetIfIdentityChanged(entity, previousNpi, previousLastName);

        // Unknown abbreviations are dropped rather than rejected: a stale client sending a
        // territory code this deployment does not stock should cost that one entry, not the whole
        // profile save.
        var known = _serviceConfiguration.StateResolver.All
            .Select(x => x.Abbr)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        entity.LicensedStateAbbrs = model.LicensedStateAbbrs
            .Where(x => known.Contains(x))
            .Select(x => x.ToUpperInvariant())
            .Distinct()
            .OrderBy(x => x)
            .ToList();

        await _context.SaveChangesAsync();

        return await GetProfile();
    }

    public async Task ChangePassword(ChangePasswordModel model)
    {
        model.Validate();

        var entity = await _context.Clinician
            .FirstOrDefaultAsync(x => x.Id == _userContextService.UserId)
            .ThrowIfNotFoundAsync(nameof(_context.Clinician));

        if (!PasswordHasher.Verify(model.CurrentPassword, entity.PasswordHash))
            throw new UnauthorizedException();

        entity.PasswordHash = PasswordHasher.Hash(model.NewPassword);
        await _context.SaveChangesAsync();
    }

    public async Task<ClinicianJobActionIdsModel> GetJobActionIds()
    {
        var clinicianId = _userContextService.UserId;

        var savedJobIds = await _context.SavedJob
            .AsNoTracking()
            .Where(x => x.ClinicianId == clinicianId)
            .Select(x => x.JobId)
            .ToListAsync();

        var applications = await _context.JobApplication
            .AsNoTracking()
            .Where(x => x.ClinicianId == clinicianId)
            .Select(x => new { x.JobId, x.IsWithdrawn })
            .ToListAsync();

        return new ClinicianJobActionIdsModel
        {
            SavedJobIds = savedJobIds,
            AppliedJobIds = applications.Select(x => x.JobId).ToList(),
            WithdrawnJobIds = applications.Where(x => x.IsWithdrawn).Select(x => x.JobId).ToList(),
        };
    }

    public async Task SaveJob(Guid jobId)
    {
        var clinicianId = _userContextService.UserId;

        await _context.Job
            .AsNoTracking()
            .AnyAsync(x => x.Id == jobId && x.IsActive && !x.IsDeleted)
            .ThrowIfNotFoundAsync(nameof(_context.Job));

        var exists = await _context.SavedJob
            .AsNoTracking()
            .AnyAsync(x => x.ClinicianId == clinicianId && x.JobId == jobId);

        // Saving something already saved is the user's intent either way — succeed quietly rather
        // than making the client care whether the bookmark was already set.
        if (exists) return;

        _context.SavedJob.Add(new DbEntity.SavedJob { ClinicianId = clinicianId, JobId = jobId });
        await _context.SaveChangesAsync();
    }

    public async Task UnsaveJob(Guid jobId)
    {
        var clinicianId = _userContextService.UserId;

        var entity = await _context.SavedJob
            .FirstOrDefaultAsync(x => x.ClinicianId == clinicianId && x.JobId == jobId);

        if (entity is null) return;

        _context.SavedJob.Remove(entity);
        await _context.SaveChangesAsync();
    }

    public async Task<ListItemsModel<JobListModel>> GetSavedJobs()
    {
        var clinicianId = _userContextService.UserId;

        var jobIds = await _context.SavedJob
            .AsNoTracking()
            .Where(x => x.ClinicianId == clinicianId)
            .Select(x => x.JobId)
            .ToListAsync();

        return await _context.Job
            .AsNoTracking()
            .WithJobIncludes()
            .Where(x => jobIds.Contains(x.Id) && x.IsActive && !x.IsDeleted)
            .OrderByDescending(x => x.PostedDate)
            .Mapper(new SearchCriteriaModel(), x => x.ToListModel())
            .ToListModel(_context);
    }

    /// <summary>
    /// Applying writes the application <b>and</b> opens a real conversation with the facility.
    /// </summary>
    /// <remarks>
    /// Without the second half, the apply form's promise ("your message goes to the recruiter")
    /// is a lie: the text would sit on <c>JobApplication.Text</c> and never appear in anyone's
    /// inbox. Two things make the recipient non-obvious. A job has no assigned recruiter of its
    /// own — only a <c>FacilityId</c> — and a conversation is capped at one facility-user
    /// participant, so a facility with six users cannot all be addressed at once. The recipient is
    /// therefore the facility's longest-tenured active user, and their party row is created on
    /// demand because <c>CreateConversation</c> requires every recipient to already have one. A
    /// facility with no active user gets no conversation; the application still stands on its own.
    /// </remarks>
    public async Task ApplyJob(Guid jobId, ApplyJobModel model)
    {
        model.Validate();

        var clinicianId = _userContextService.UserId;

        var job = await _context.Job
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == jobId && x.IsActive && !x.IsDeleted)
            .ThrowIfNotFoundAsync(nameof(_context.Job));

        await _context.JobApplication
            .AsNoTracking()
            .AnyAsync(x => x.ClinicianId == clinicianId && x.JobId == jobId)
            .ThrowIfExistsAsync("You have already applied to this job.");

        _context.JobApplication.Add(new DbEntity.JobApplication
        {
            ClinicianId = clinicianId,
            JobId = jobId,
            Text = model.Text,
            Status = JobApplicationStatusConstants.New,
        });

        await EnsureParty(clinicianId);
        await _context.SaveChangesAsync();

        var recipientPartyId = await ResolveFacilityRecipientParty(job.FacilityId);
        if (recipientPartyId is null) return;

        var subject = $"{job.Title} ({job.ReferenceId})";
        if (subject.Length > DbEntity.Conversation.MaxLengthValues.Subject)
            subject = subject[..DbEntity.Conversation.MaxLengthValues.Subject];

        await _messageService.CreateConversation(new CreateConversationModel
        {
            Subject = subject,
            JobId = job.Id,
            RecipientPartyIds = [recipientPartyId.Value],
            Body = model.Text,
        });
    }

    /// <summary>
    /// The clinician pulls their application. The row survives — re-applying is a conflict, not a
    /// new row — so a facility that already interviewed someone does not lose the record of it.
    /// </summary>
    public async Task WithdrawApplication(Guid jobId)
    {
        var clinicianId = _userContextService.UserId;

        var entity = await _context.JobApplication
            .FirstOrDefaultAsync(x => x.ClinicianId == clinicianId && x.JobId == jobId)
            .ThrowIfNotFoundAsync(nameof(_context.JobApplication));

        if (entity.IsWithdrawn) return;

        entity.IsWithdrawn = true;
        entity.WithdrawnTimestamp = _dateService.CurrentDate;
        await _context.SaveChangesAsync();
    }

    /// <summary>
    /// Creates the caller's messaging identity if it is missing. Registered accounts get one at
    /// sign-up; seeded ones are lazy, and without this an applicant card would carry a null party
    /// id and the facility's "Message applicant" button would have nothing to address.
    /// </summary>
    private async Task EnsureParty(Guid clinicianId)
    {
        var exists = await _context.Party.AsNoTracking().AnyAsync(x => x.ClinicianId == clinicianId);
        if (exists) return;

        _context.Party.Add(new DbEntity.Party { ClinicianId = clinicianId });
    }

    private async Task<Guid?> ResolveFacilityRecipientParty(Guid facilityId)
    {
        var recipient = await _context.FacilityUser
            .AsNoTracking()
            .Where(x => x.FacilityId == facilityId && x.IsActive)
            .OrderBy(x => x.CreatedTimestamp)
            .FirstOrDefaultAsync();

        if (recipient is null) return null;

        var party = await _context.Party.FirstOrDefaultAsync(x => x.FacilityUserId == recipient.Id);
        if (party is not null) return party.Id;

        party = new DbEntity.Party { FacilityUserId = recipient.Id };
        _context.Party.Add(party);
        await _context.SaveChangesAsync();
        return party.Id;
    }

    private TokenResultModel IssueToken(DbEntity.Clinician entity)
    {
        var (accessToken, expiresAtUtc) = _tokenService.Create(entity.Id, entity.Email, TokenService.ClinicianRole);
        return new TokenResultModel
        {
            AccessToken = accessToken,
            ExpiresAtUtc = expiresAtUtc.ToLocalDateTime(),
            Role = TokenService.ClinicianRole,
            UserId = entity.Id,
        };
    }

    /// <summary>
    /// Loads by email for the two methods that run before the request has a caller. Registration
    /// lower-cases the stored address and this lower-cases the lookup, so the two always agree —
    /// PostgreSQL string comparison is case-sensitive by default, and an account registered as
    /// <c>Jane@Example.com</c> that cannot then sign in as <c>jane@example.com</c> is a classic
    /// and entirely silent failure.
    /// </summary>
    private Task<DbEntity.Clinician?> LoadByEmail(string email)
    {
        var normalized = Normalize(email);
        return _context.Clinician.FirstOrDefaultAsync(x => x.Email == normalized);
    }

    /// <summary>
    /// Mirrors <c>FacilityUserService.UniqueFacilitySlug</c>: a base slug from the clinician's
    /// name, suffixed with <c>-2</c>, <c>-3</c>, … until it does not collide. Computed once, at
    /// registration — see the note on <c>Clinician.Slug</c> about why it is never recomputed.
    /// </summary>
    private async Task<string> UniqueClinicianSlug(string firstName, string lastName)
    {
        var baseSlug = SeoSlug.From($"{firstName} {lastName}");
        if (string.IsNullOrEmpty(baseSlug)) baseSlug = "clinician";

        var slug = baseSlug;
        var suffix = 2;
        while (await _context.Clinician.AsNoTracking().AnyAsync(x => x.Slug == slug))
        {
            slug = $"{baseSlug}-{suffix++}";
        }

        return slug;
    }

    private static string Normalize(string email) => email.Trim().ToLowerInvariant();
}
