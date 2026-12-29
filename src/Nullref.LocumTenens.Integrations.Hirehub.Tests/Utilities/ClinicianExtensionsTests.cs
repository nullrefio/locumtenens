namespace Nullref.LocumTenens.Integrations.Hirehub.Tests.Utilities;

public class ClinicianExtensionsTests : HirehubTestBase
{
    [Fact]
    public void ToHirehubModel_MapsNameEmailAndPrefersTheMobileNumber()
    {
        // Arrange
        var clinician = LoadClinician();
        clinician.PhoneMobile = "555-0100";
        clinician.PhoneHome = "555-0199";

        // Act
        var model = clinician.ToHirehubModel();

        // Assert
        Assert.Equal(clinician.FirstName, model.FirstName);
        Assert.Equal(clinician.LastName, model.LastName);
        Assert.Equal(clinician.Email, model.Email);
        Assert.Equal("555-0100", model.Phone);
        Assert.Equal(TimeSpan.Zero, model.SourceUpdatedAt!.Value.Offset);
    }

    [Fact]
    public void ToHirehubModel_NoMobileNumber_FallsBackToTheHomeNumber()
    {
        // Arrange
        var clinician = LoadClinician();
        clinician.PhoneMobile = null;
        clinician.PhoneHome = "555-0199";

        // Act / Assert
        Assert.Equal("555-0199", clinician.ToHirehubModel().Phone);
    }

    [Fact]
    public void ToHirehubModel_NeverExposesAnythingBeyondTheFourPersonFieldsAndItsId()
    {
        // Arrange: the client's model carries more than this site sends (HomeCity, HomeState, ...),
        // so this checks what gets populated for a clinician with a full profile, not what exists.
        var clinician = LoadClinician();
        clinician.PhoneMobile = "555-0100";

        // Act
        var model = clinician.ToHirehubModel();
        var populated = typeof(BatchIntegrationCandidateItemModel).GetProperties()
            .Where(x => x.GetValue(model) is not (null or System.Collections.ICollection { Count: 0 }))
            .Select(x => x.Name)
            .Order()
            .ToList();

        // Assert
        Assert.Equal(["Email", "ExternalId", "FirstName", "LastName", "Phone", "SourceUpdatedAt"], populated);
    }

    [Theory]
    [InlineData("cv.pdf", 100, true)]
    [InlineData("cv.DOCX", 100, true)]
    [InlineData("cv.doc", 100, true)]
    [InlineData("scan.png", 100, false)]
    [InlineData("cv.pdf", 0, false)]
    [InlineData("cv.pdf", ClinicianExtensions.MaxResumeBytes + 1, false)]
    public void IsHirehubResume_OnlyPdfDocAndDocxUpTo10Mb(string fileName, int size, bool expected)
    {
        // Arrange
        var document = new DbEntity.ClinicianDocument
        {
            DocumentType = DocumentTypeConstants.Resume,
            FileName = fileName,
            Content = new byte[size],
        };

        // Act / Assert
        Assert.Equal(expected, document.IsHirehubResume());
    }

    [Fact]
    public void IsHirehubResume_ADocumentThatIsNotAResume_IsFalse()
    {
        // Arrange
        var document = new DbEntity.ClinicianDocument
        {
            DocumentType = DocumentTypeConstants.StateLicense,
            FileName = "license.pdf",
            Content = new byte[10],
        };

        // Act / Assert
        Assert.False(document.IsHirehubResume());
    }

    [Fact]
    public void ToHirehubModel_NoPhoneAtAll_SendsNone()
    {
        // Arrange
        var clinician = LoadClinician();
        clinician.PhoneMobile = " ";
        clinician.PhoneHome = null;

        // Act / Assert
        Assert.Null(clinician.ToHirehubModel().Phone);
    }

    [Fact]
    public void WithHirehubIncludes_LoadsTheStateDisciplineAndSpecialty()
    {
        // Act
        var clinician = LoadClinician();

        // Assert: the seeded clinician has a full profile, and the supplemental answers read these.
        Assert.NotNull(clinician.State);
        Assert.NotNull(clinician.Discipline);
        Assert.NotNull(clinician.Specialty);
    }
}
