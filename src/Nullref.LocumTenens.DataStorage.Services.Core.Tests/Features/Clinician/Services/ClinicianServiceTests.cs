using Nullref.LocumTenens.DataStorage.Services.Core.Features.Auth.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Clinician.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Clinician.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Message.Services;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Tests.Features.Clinician.Services;

/// <summary>
/// The clinician side: registration, sign-in, profile, saved jobs and applying.
/// </summary>
public class ClinicianServiceTests : TestBase
{
    private readonly ClinicianService _sut;

    public ClinicianServiceTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        _sut = GetService<ClinicianService>(tokenService, GetService<MessageService>());
    }

    // ------------------------------------------------------------------------------------ signup

    [Fact]
    public async Task Register_CreatesTheAccount_AndReturnsAUsableToken()
    {
        var result = await _sut.Register(NewRegistration("newbie@test.example"));

        Assert.False(string.IsNullOrWhiteSpace(result.AccessToken));
        Assert.True(context.Clinician.Any(x => x.Email == "newbie@test.example"));
    }

    /// <summary>
    /// The password is never stored, only its hash — and the hash must not be the password.
    /// </summary>
    [Fact]
    public async Task Register_StoresAHash_NotThePassword()
    {
        await _sut.Register(NewRegistration("hash@test.example"));

        var row = context.Clinician.AsNoTracking().Single(x => x.Email == "hash@test.example");
        Assert.NotEqual("Sup3rSecret!", row.PasswordHash);
        Assert.True(PasswordHasher.Verify("Sup3rSecret!", row.PasswordHash));
    }

    [Fact]
    public async Task Register_RejectsADuplicateEmail_CaseInsensitively()
    {
        var existing = context.Clinician.AsNoTracking().First();

        await Assert.ThrowsAnyAsync<Exception>(
            () => _sut.Register(NewRegistration(existing.Email.ToUpperInvariant())));
    }

    [Fact]
    public async Task Login_SucceedsWithTheSeededDemoPassword()
    {
        var existing = context.Clinician.AsNoTracking().First();

        var result = await _sut.Login(new LoginModel { Email = existing.Email, Password = "test" });

        Assert.False(string.IsNullOrWhiteSpace(result.AccessToken));
    }

    [Fact]
    public async Task Login_RejectsAWrongPassword()
    {
        var existing = context.Clinician.AsNoTracking().First();

        await Assert.ThrowsAsync<UnauthorizedException>(
            () => _sut.Login(new LoginModel { Email = existing.Email, Password = "not-the-password" }));
    }

    /// <summary>
    /// The message is deliberately the same for an unknown address and a wrong password, so the
    /// endpoint cannot be used to enumerate who has an account.
    /// </summary>
    [Fact]
    public async Task Login_RejectsAnUnknownEmail_WithTheSameMessageAsAWrongPassword()
    {
        var existing = context.Clinician.AsNoTracking().First();

        var unknown = await Assert.ThrowsAsync<UnauthorizedException>(
            () => _sut.Login(new LoginModel { Email = "nobody@test.example", Password = "test" }));
        var wrong = await Assert.ThrowsAsync<UnauthorizedException>(
            () => _sut.Login(new LoginModel { Email = existing.Email, Password = "wrong" }));

        Assert.Equal(wrong.Message, unknown.Message);
    }

    // ----------------------------------------------------------------------------------- profile

    [Fact]
    public async Task GetProfile_ReturnsTheSignedInClinician()
    {
        var clinician = context.Clinician.AsNoTracking().First();
        SignInAs(clinician.Id);

        var result = await _sut.GetProfile();

        Assert.Equal(clinician.Id, result.ClinicianId);
        Assert.Equal(clinician.Email, result.Email);
    }

    [Fact]
    public async Task GetProfile_ThrowsForAnAnonymousCaller()
    {
        SignOut();

        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.GetProfile());
    }

    [Fact]
    public async Task ChangePassword_RejectsAWrongCurrentPassword()
    {
        var clinician = context.Clinician.AsNoTracking().First();
        SignInAs(clinician.Id);

        await Assert.ThrowsAsync<UnauthorizedException>(
            () => _sut.ChangePassword(new ChangePasswordModel
            {
                CurrentPassword = "not-it",
                NewPassword = "Sup3rSecret!",
            }));
    }

    [Fact]
    public async Task ChangePassword_ReplacesTheHash_AndTheNewPasswordWorks()
    {
        var clinician = context.Clinician.AsNoTracking().First();
        SignInAs(clinician.Id);

        await _sut.ChangePassword(new ChangePasswordModel
        {
            CurrentPassword = "test",
            NewPassword = "Sup3rSecret!",
        });
        context.ChangeTracker.Clear();

        var row = context.Clinician.AsNoTracking().Single(x => x.Id == clinician.Id);
        Assert.True(PasswordHasher.Verify("Sup3rSecret!", row.PasswordHash));
        Assert.False(PasswordHasher.Verify("test", row.PasswordHash));
    }

    // -------------------------------------------------------------------------------- saved jobs

    [Fact]
    public async Task SaveJob_ThenUnsaveJob_RoundTrips()
    {
        var clinician = context.Clinician.AsNoTracking().First();
        SignInAs(clinician.Id);
        var job = context.Job.AsNoTracking().First(x => x.IsActive && !x.IsDeleted);

        await _sut.SaveJob(job.Id);
        Assert.Contains(job.Id, (await _sut.GetJobActionIds()).SavedJobIds);

        await _sut.UnsaveJob(job.Id);
        Assert.DoesNotContain(job.Id, (await _sut.GetJobActionIds()).SavedJobIds);
    }

    /// <summary>
    /// The bookmark button fires on every click, including the double one. Saving twice must not
    /// throw and must not leave two rows.
    /// </summary>
    [Fact]
    public async Task SaveJob_IsIdempotent()
    {
        var clinician = context.Clinician.AsNoTracking().First();
        SignInAs(clinician.Id);
        var job = context.Job.AsNoTracking().First(x => x.IsActive && !x.IsDeleted);

        await _sut.SaveJob(job.Id);
        await _sut.SaveJob(job.Id);
        context.ChangeTracker.Clear();

        Assert.Equal(1, context.SavedJob.Count(x => x.ClinicianId == clinician.Id && x.JobId == job.Id));
    }

    [Fact]
    public async Task SaveJob_ThrowsForAnUnknownJob()
    {
        SignInAs(context.Clinician.AsNoTracking().First().Id);

        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.SaveJob(Guid.NewGuid()));
    }

    // ---------------------------------------------------------------------------------- applying

    [Fact]
    public async Task ApplyJob_CreatesTheApplicationAtNew()
    {
        var clinician = context.Clinician.AsNoTracking().First();
        SignInAs(clinician.Id);
        var job = UnappliedJob(clinician.Id);

        await _sut.ApplyJob(job.Id, new ApplyJobModel { Text = "I am interested in this assignment." });
        context.ChangeTracker.Clear();

        var application = context.JobApplication
            .AsNoTracking()
            .Single(x => x.ClinicianId == clinician.Id && x.JobId == job.Id);

        Assert.Equal(JobApplicationStatusConstants.New, application.Status);
        Assert.False(application.IsWithdrawn);
    }

    /// <summary>
    /// Applying opens the conversation at the same time. A facility that can see an applicant but
    /// cannot reply to them is the single most common complaint about boards of this kind.
    /// </summary>
    [Fact]
    public async Task ApplyJob_OpensAMessageThreadWithTheFacility()
    {
        var clinician = context.Clinician.AsNoTracking().First();
        SignInAs(clinician.Id);
        var job = UnappliedJob(clinician.Id);

        await _sut.ApplyJob(job.Id, new ApplyJobModel { Text = "Opening a thread." });
        context.ChangeTracker.Clear();

        Assert.True(context.Conversation.Any(x => x.JobId == job.Id));
    }

    [Fact]
    public async Task ApplyJob_RefusesASecondApplicationToTheSameJob()
    {
        var clinician = context.Clinician.AsNoTracking().First();
        SignInAs(clinician.Id);
        var job = UnappliedJob(clinician.Id);

        await _sut.ApplyJob(job.Id, new ApplyJobModel { Text = "First." });
        context.ChangeTracker.Clear();

        await Assert.ThrowsAnyAsync<Exception>(
            () => _sut.ApplyJob(job.Id, new ApplyJobModel { Text = "Second." }));
    }

    [Fact]
    public async Task ApplyJob_ThrowsForADeletedJob()
    {
        var clinician = context.Clinician.AsNoTracking().First();
        SignInAs(clinician.Id);
        var job = UnappliedJob(clinician.Id);

        var tracked = context.Job.Find(job.Id)!;
        tracked.IsDeleted = true;
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        await Assert.ThrowsAsync<EntityNotFoundException>(
            () => _sut.ApplyJob(job.Id, new ApplyJobModel { Text = "Too late." }));
    }

    /// <summary>
    /// Withdrawing keeps the row. A facility that already interviewed someone should not have the
    /// record vanish, and re-applying stays a conflict rather than becoming a fresh application.
    /// </summary>
    [Fact]
    public async Task WithdrawApplication_KeepsTheRow_AndFlagsIt()
    {
        SignInAs(Clinician.Id);
        var application = AddApplication(Clinician.Id, Jobs[0].Id);

        await _sut.WithdrawApplication(application.JobId);
        context.ChangeTracker.Clear();

        var row = context.JobApplication.AsNoTracking().Single(x => x.Id == application.Id);
        Assert.True(row.IsWithdrawn);
        Assert.NotNull(row.WithdrawnTimestamp);
        Assert.Equal(application.Status, row.Status);
    }

    [Fact]
    public async Task WithdrawApplication_IsIdempotent()
    {
        SignInAs(Clinician.Id);
        var application = AddApplication(Clinician.Id, Jobs[0].Id);

        await _sut.WithdrawApplication(application.JobId);
        context.ChangeTracker.Clear();
        await _sut.WithdrawApplication(application.JobId);

        Assert.True(context.JobApplication.AsNoTracking().Single(x => x.Id == application.Id).IsWithdrawn);
    }

    [Fact]
    public async Task GetJobActionIds_SeparatesAppliedFromWithdrawn()
    {
        SignInAs(Clinician.Id);
        var application = AddApplication(Clinician.Id, Jobs[0].Id);

        await _sut.WithdrawApplication(application.JobId);
        context.ChangeTracker.Clear();

        var ids = await _sut.GetJobActionIds();
        Assert.Contains(application.JobId, ids.WithdrawnJobIds);
    }

    private DbEntity.Job UnappliedJob(Guid clinicianId)
        => context.Job
            .AsNoTracking()
            .OrderBy(x => x.ReferenceId)
            .First(x => x.IsActive
                && !x.IsDeleted
                && !context.JobApplication.Any(a => a.JobId == x.Id && a.ClinicianId == clinicianId));

    private RegisterClinicianModel NewRegistration(string email) => new()
    {
        FirstName = "Test",
        LastName = "Clinician",
        Email = email,
        Password = "Sup3rSecret!",
    };
}
