using Nullref.Docuparse.Models;
using Nullref.Docuparse.Parsing;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Location.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Notification.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.NpiData.Services;
using Nullref.NpiData.ApiClient;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Notification.Services;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Tests;

/// <summary>
/// Hand-written fakes for the vendor seams (standards.md §24: prefer real collaborators and fakes
/// over mocks). Each one records what it was asked and never throws, the same contract the real
/// seam implementations keep.
/// </summary>
public sealed class FakeLocationLookupService : ILocationLookupService
{
    /// <summary>Terms that resolve, and to where. Anything else resolves to nothing, like an
    /// unreachable GeoLocation gateway.</summary>
    public Dictionary<string, (double Latitude, double Longitude)> Known { get; } = new(StringComparer.OrdinalIgnoreCase);

    public List<string> Requested { get; } = [];

    public Task<(double Latitude, double Longitude)?> ResolveCoordinates(string term)
    {
        Requested.Add(term);
        return Task.FromResult<(double, double)?>(Known.TryGetValue(term, out var hit) ? hit : null);
    }
}

/// <summary>The NpiData gateway with a scripted answer. <see cref="Outcome"/> is what every verify returns.</summary>
public sealed class FakeNpiDataGateway : INpiDataGateway
{
    public NpiVerifyOutcome Outcome { get; set; } = new(true, true, false);

    public List<(string Npi, string LastName)> Verified { get; } = [];

    public NpiProviderSummary? Summary { get; set; } = new("Anesthesiology", "OH");

    public NpiMarketBrief? Brief { get; set; }

    public IReadOnlyList<OrganizationListModel>? Employers { get; set; }

    public Task<NpiVerifyOutcome> Verify(string npi, string lastName)
    {
        Verified.Add((npi, lastName));
        return Task.FromResult(Outcome);
    }

    public Task<NpiProviderSummary?> GetProviderSummary(string npi) => Task.FromResult(Summary);

    public Task<NpiMarketBrief?> GetMarketBrief(string registrySlug, string? state) => Task.FromResult(Brief);

    public Task<IReadOnlyList<OrganizationListModel>?> GetEmployers(string registrySlug, string state, int count)
        => Task.FromResult(Employers);
}

public sealed class FakeNotificationService : INotificationService
{
    public List<(Guid ClinicianId, NotificationMessage Message)> ToClinicians { get; } = [];
    public List<(Guid FacilityUserId, NotificationMessage Message)> ToFacilityUsers { get; } = [];

    public Task NotifyClinician(Guid clinicianId, NotificationMessage message)
    {
        ToClinicians.Add((clinicianId, message));
        return Task.CompletedTask;
    }

    public Task NotifyFacilityUser(Guid facilityUserId, NotificationMessage message)
    {
        ToFacilityUsers.Add((facilityUserId, message));
        return Task.CompletedTask;
    }
}

public sealed class FakePasswordResetDelivery : IPasswordResetDelivery
{
    public List<(string Email, string Token)> ResetTokens { get; } = [];
    public List<(string Email, string FacilityName, string Token)> Invitations { get; } = [];

    public Task SendResetToken(string email, string displayName, string token, DateTime expiresAtUtc)
    {
        ResetTokens.Add((email, token));
        return Task.CompletedTask;
    }

    public Task SendInvitation(string email, string displayName, string facilityName, string token, DateTime expiresAtUtc)
    {
        Invitations.Add((email, facilityName, token));
        return Task.CompletedTask;
    }
}

/// <summary>
/// Stands in for the Docuparse engine, which is a vendor library (and whose structured pass is
/// Windows-only). Returns whatever <see cref="Next"/> says, or throws when <see cref="Throw"/> is
/// set — the two outcomes <c>ClinicianDocumentService</c> has to handle.
/// </summary>
public sealed class FakeResumeParser : IResumeDocumentParser
{
    /// <summary>What the next parse returns. Null models "the parser gave up".</summary>
    public Func<ResumeStandardItem?> Next { get; set; } = () => new ResumeStandardItem();

    public bool Throw { get; set; }

    public int ParseCount { get; private set; }

    public IReadOnlyList<string> SupportedExtensions { get; } = [".pdf", ".docx", ".doc", ".txt"];

    public bool CanParse(string fileExtension)
        => SupportedExtensions.Contains(fileExtension, StringComparer.OrdinalIgnoreCase);

    public ResumeStandardItem Parse(byte[] fileData, string fileExtension, ParseParameter options)
    {
        ParseCount++;
        if (Throw) throw new InvalidOperationException("The parser failed.");
        return Next()!;
    }

    public ResumeStandardItem ParseFile(string path, ParseParameter options)
        => Parse(File.ReadAllBytes(path), Path.GetExtension(path), options);
}
