namespace Nullref.LocumTenens.Integrations.Hirehub.Tests.Services;

public class HirehubClinicianServiceTests : HirehubTestBase
{
    public HirehubClinicianServiceTests()
    {
        // The smallTest clinician has no documents; each test arranges exactly the ones it needs.
        // Cleared anyway so a seeder that starts adding some does not change what these tests mean.
        context.ClinicianDocument.RemoveRange(context.ClinicianDocument);
        context.SaveChanges();
        context.ChangeTracker.Clear();
    }

    private DbEntity.ClinicianDocument AddResume(
        string fileName = "cv.pdf",
        int size = 64,
        bool current = true,
        DocumentTypeConstants type = DocumentTypeConstants.Resume)
    {
        var document = new DbEntity.ClinicianDocument
        {
            ClinicianId = context.Clinician.AsNoTracking().First().Id,
            DocumentType = type,
            FileName = fileName,
            FileExtension = Path.GetExtension(fileName).ToLowerInvariant(),
            ContentType = "application/pdf",
            ByteCount = size,
            Content = new byte[size],
            IsCurrent = current,
        };
        context.ClinicianDocument.Add(document);
        context.SaveChanges();
        context.ChangeTracker.Clear();
        return document;
    }

    [Fact]
    public async Task Push_ActiveClinician_SendsABatchOfOneUnderTheirId()
    {
        // Arrange
        var clinician = LoadClinician();

        // Act
        var result = await NewClinicianService().Push(clinician);

        // Assert
        Assert.Equal(HirehubPushOutcome.Created, result.Outcome);
        var pushed = Assert.Single(pushedCandidates);
        Assert.Equal(clinician.Email, pushed.Email);
        Assert.Equal(clinician.Id.ToString(), pushed.ExternalId);
        Assert.Equal([1], candidateBatchSizes);
        candidateClient.Verify(x => x.UpsertBatchAsync(It.IsAny<string>(), It.IsAny<BatchUpsertIntegrationCandidatesModel>()), Times.Once);
    }

    [Fact]
    public async Task Push_InactiveClinician_IsSkipped()
    {
        // Arrange
        var clinician = LoadClinician();
        clinician.IsActive = false;

        // Act
        var result = await NewClinicianService().Push(clinician);

        // Assert
        Assert.Equal(HirehubPushOutcome.Skipped, result.Outcome);
        Assert.Empty(pushedCandidates);
    }

    [Fact]
    public async Task Push_EmailBelongsToAnotherHirehubCandidate_ReturnsTheConflictCode()
    {
        // Arrange
        candidateClient
            .Setup(x => x.UpsertBatchAsync(It.IsAny<string>(), It.IsAny<BatchUpsertIntegrationCandidatesModel>()))
            .ReturnsAsync((string _, BatchUpsertIntegrationCandidatesModel body) => CandidateAnswer(
                body.Items.Select(x => x.ExternalId),
                _ => IntegrationBatchItemStatusConstants.Failed,
                errorCode: "email_belongs_to_another_candidate"));

        // Act
        var result = await NewClinicianService().Push(LoadClinician());

        // Assert
        Assert.Equal(HirehubPushOutcome.Failed, result.Outcome);
        Assert.Equal("email_belongs_to_another_candidate", result.Code);
        Assert.False(result.IsFatal);
    }

    [Fact]
    public async Task Push_IntegrationDisabled_Skips()
    {
        // Arrange
        settings.Enabled = false;

        // Act
        var result = await NewClinicianService().Push(LoadClinician());

        // Assert
        Assert.Equal(HirehubPushOutcome.Skipped, result.Outcome);
        client.VerifyGet(x => x.Candidates, Times.Never);
    }

    [Fact]
    public async Task UploadResume_PdfOnFile_SendsItWithItsNameAndType()
    {
        // Arrange
        var resume = AddResume("jane-cv.pdf", 64);
        // Act
        var result = await NewClinicianService().UploadResume(resume.ClinicianId);

        // Assert
        Assert.Equal(HirehubPushOutcome.Updated, result.Outcome);
        var sent = Assert.Single(uploadedFiles);
        Assert.Equal("jane-cv.pdf", sent.FileName);
        Assert.Equal("application/pdf", sent.ContentType);
        Assert.Equal((resume.ClinicianId.ToString(), "jane-cv.pdf"), Assert.Single(uploadedResumes));
        Assert.Equal([1], resumeBatchSizes);
    }

    [Fact]
    public async Task UploadResume_OnlyAnImage_IsSkipped()
    {
        // Arrange
        var resume = AddResume("scan.png", 64);

        // Act
        var result = await NewClinicianService().UploadResume(resume.ClinicianId);

        // Assert
        Assert.Equal(HirehubPushOutcome.Skipped, result.Outcome);
        Assert.Empty(uploadedFiles);
    }

    [Fact]
    public async Task UploadResume_PrefersTheCurrentResume()
    {
        // Arrange
        AddResume("old.pdf", 10, current: false);
        var primary = AddResume("primary.pdf", 10, current: true);
        // Act
        await NewClinicianService().UploadResume(primary.ClinicianId);

        // Assert
        Assert.Equal("primary.pdf", Assert.Single(uploadedFiles).FileName);
    }

    [Fact]
    public async Task UploadResume_PrefersTheTypesetCurriculumVitaeOverTheResume()
    {
        // Arrange
        AddResume("resume.pdf", 10, current: true);
        var cv = AddResume("typeset-cv.pdf", 10, current: true, type: DocumentTypeConstants.CurriculumVitae);
        // Act
        await NewClinicianService().UploadResume(cv.ClinicianId);

        // Assert
        Assert.Equal("typeset-cv.pdf", Assert.Single(uploadedFiles).FileName);
    }

    [Fact]
    public async Task Sync_UploadsTheResumeOnlyWhenHirehubHasNone()
    {
        // Arrange
        AddResume();
        candidateClient
            .Setup(x => x.UpsertBatchAsync(It.IsAny<string>(), It.IsAny<BatchUpsertIntegrationCandidatesModel>()))
            .ReturnsAsync((string _, BatchUpsertIntegrationCandidatesModel body) =>
                CandidateAnswer(body.Items.Select(x => x.ExternalId), _ => IntegrationBatchItemStatusConstants.Created, hasResume: false));

        // Act
        var first = await NewClinicianService().Sync();
        candidateClient
            .Setup(x => x.UpsertBatchAsync(It.IsAny<string>(), It.IsAny<BatchUpsertIntegrationCandidatesModel>()))
            .ReturnsAsync((string _, BatchUpsertIntegrationCandidatesModel body) =>
                CandidateAnswer(body.Items.Select(x => x.ExternalId), _ => IntegrationBatchItemStatusConstants.Updated, hasResume: true));
        var second = await NewClinicianService().Sync();

        // Assert
        Assert.Equal(1, first.ResumesUploaded);
        Assert.Equal(0, second.ResumesUploaded);
        Assert.Single(uploadedFiles);
    }

    [Fact]
    public async Task Sync_SkipsInactiveClinicians()
    {
        // Arrange
        var tracked = context.Clinician.First();
        tracked.IsActive = false;
        context.SaveChanges();
        context.ChangeTracker.Clear();

        // Act
        var result = await NewClinicianService().Sync();

        // Assert
        Assert.Equal(0, result.Total);
    }

    [Fact]
    public async Task UploadResume_NoDocuments_IsSkipped()
    {
        // Act
        var result = await NewClinicianService().UploadResume(LoadClinician().Id);

        // Assert
        Assert.Equal(HirehubPushOutcome.Skipped, result.Outcome);
        Assert.Empty(uploadedFiles);
    }

    [Fact]
    public async Task UploadResume_OnlyADocumentThatIsNotAResume_IsSkipped()
    {
        // Arrange
        var license = AddResume("license.pdf", 64, type: DocumentTypeConstants.StateLicense);

        // Act
        var result = await NewClinicianService().UploadResume(license.ClinicianId);

        // Assert
        Assert.Equal(HirehubPushOutcome.Skipped, result.Outcome);
        Assert.Empty(uploadedFiles);
    }

    [Fact]
    public async Task UploadResume_CurrentResumeIsAnImage_FallsBackToAnOlderPdf()
    {
        // Arrange
        AddResume("older.pdf", 10, current: false);
        var image = AddResume("scan.png", 10, current: true);
        // Act
        var result = await NewClinicianService().UploadResume(image.ClinicianId);

        // Assert
        Assert.Equal(HirehubPushOutcome.Updated, result.Outcome);
        Assert.Equal("older.pdf", Assert.Single(uploadedFiles).FileName);
    }

    [Fact]
    public async Task Push_ById_LoadsAndPushesTheClinician()
    {
        // Arrange
        var clinician = LoadClinician();

        // Act
        var result = await NewClinicianService().Push(clinician.Id);

        // Assert
        Assert.Equal(HirehubPushOutcome.Created, result.Outcome);
        Assert.Equal(clinician.Email, Assert.Single(pushedCandidates).Email);
    }

    [Fact]
    public async Task Push_UnknownClinician_FailsWithoutCallingHirehub()
    {
        // Act
        var result = await NewClinicianService().Push(Guid.NewGuid());

        // Assert
        Assert.Equal(HirehubPushOutcome.Failed, result.Outcome);
        Assert.Equal("entity_not_found", result.Code);
        Assert.Empty(pushedCandidates);
    }

    [Fact]
    public async Task Sync_Since_PushesOnlyWhatChangedAtOrAfterIt()
    {
        // Act
        var none = await NewClinicianService().Sync(DateTime.UtcNow.AddDays(1));
        var all = await NewClinicianService().Sync(DateTime.UtcNow.AddDays(-1));

        // Assert
        Assert.Equal(0, none.Total);
        Assert.Equal(1, all.Total);
    }

    /// <summary>Adds clinicians until there are <paramref name="total"/>, each with a PDF resume.</summary>
    private void AddClinicians(int total)
    {
        for (var i = context.Clinician.Count(); i < total; i++)
        {
            context.Clinician.Add(new DbEntity.Clinician
            {
                FirstName = "Clin",
                LastName = $"Number{i}",
                Slug = $"clin-number-{i}",
                Email = $"clinician{i}@example.com",
                PasswordHash = "x",
            });
        }

        context.SaveChanges();
        foreach (var id in context.Clinician.AsNoTracking().Select(x => x.Id).ToList())
        {
            context.ClinicianDocument.Add(new DbEntity.ClinicianDocument
            {
                ClinicianId = id,
                DocumentType = DocumentTypeConstants.Resume,
                FileName = $"{id}.pdf",
                FileExtension = ".pdf",
                ContentType = "application/pdf",
                ByteCount = 8,
                Content = new byte[8],
                IsCurrent = true,
            });
        }

        context.SaveChanges();
        context.ChangeTracker.Clear();
        Assert.Equal(total, context.Clinician.Count());
    }

    [Fact]
    public async Task Sync_SendsManyCliniciansPerRequest_NotOneRequestPerClinician()
    {
        // Arrange: SyncBatchSize is 2 in these tests.
        AddClinicians(5);
        candidateClient
            .Setup(x => x.UpsertBatchAsync(It.IsAny<string>(), It.IsAny<BatchUpsertIntegrationCandidatesModel>()))
            .Callback((string _, BatchUpsertIntegrationCandidatesModel body) => candidateBatchSizes.Add(body.Items.Count))
            .ReturnsAsync((string _, BatchUpsertIntegrationCandidatesModel body) =>
                CandidateAnswer(body.Items.Select(x => x.ExternalId), _ => IntegrationBatchItemStatusConstants.Created));

        // Act
        var result = await NewClinicianService().Sync();

        // Assert
        Assert.Equal(5, result.Created);
        Assert.Equal([2, 2, 1], candidateBatchSizes);
    }

    [Fact]
    public async Task Sync_BatchSizeSettingAboveHirehubsLimit_IsCappedAtTheLimit()
    {
        // Arrange
        settings.SyncBatchSize = 100_000;

        // Act
        await NewClinicianService().Sync();

        // Assert
        Assert.All(candidateBatchSizes, size => Assert.True(size <= CandidateClientExtensions.MaxBatchSize));
    }

    [Fact]
    public async Task Sync_ManyResumesToUpload_GoInRequestsOfAtMostTheResumeBatchLimit()
    {
        // Arrange
        var total = CandidateClientExtensions.MaxResumeBatchSize + 5;
        AddClinicians(total);
        settings.SyncBatchSize = 100;
        candidateClient
            .Setup(x => x.UpsertBatchAsync(It.IsAny<string>(), It.IsAny<BatchUpsertIntegrationCandidatesModel>()))
            .ReturnsAsync((string _, BatchUpsertIntegrationCandidatesModel body) =>
                CandidateAnswer(body.Items.Select(x => x.ExternalId), _ => IntegrationBatchItemStatusConstants.Created, hasResume: false));

        // Act
        var result = await NewClinicianService().Sync();

        // Assert
        Assert.Equal(total, result.ResumesUploaded);
        Assert.Equal([CandidateClientExtensions.MaxResumeBatchSize, 5], resumeBatchSizes);
    }

    [Fact]
    public async Task Sync_ResumeUploadFailsForOne_TheClinicianStillCountsAsPushed()
    {
        // Arrange
        AddResume();
        candidateClient
            .Setup(x => x.UpsertBatchAsync(It.IsAny<string>(), It.IsAny<BatchUpsertIntegrationCandidatesModel>()))
            .ReturnsAsync((string _, BatchUpsertIntegrationCandidatesModel body) =>
                CandidateAnswer(body.Items.Select(x => x.ExternalId), _ => IntegrationBatchItemStatusConstants.Created, hasResume: false));
        candidateClient
            .Setup(x => x.UploadResumesAsync(It.IsAny<string>(), It.IsAny<IEnumerable<string>>(), It.IsAny<IEnumerable<FileParameter>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string _, IEnumerable<string> ids, IEnumerable<FileParameter> _, CancellationToken _) =>
                CandidateAnswer(ids, _ => IntegrationBatchItemStatusConstants.Failed, errorCode: "payload_too_large"));

        // Act
        var result = await NewClinicianService().Sync();

        // Assert
        Assert.Equal(1, result.Created);
        Assert.Equal(0, result.Failed);
        Assert.Equal(0, result.ResumesUploaded);
    }

    [Fact]
    public async Task Sync_WholeBatchRequestFailsWithAServerError_FailsThoseCliniciansWithoutThrowing()
    {
        // Arrange
        candidateClient
            .Setup(x => x.UpsertBatchAsync(It.IsAny<string>(), It.IsAny<BatchUpsertIntegrationCandidatesModel>()))
            .ThrowsAsync(new ApiException("boom", 500, string.Empty, new Dictionary<string, IEnumerable<string>>(), null));

        // Act
        var result = await NewClinicianService().Sync();

        // Assert
        Assert.Equal(1, result.Failed);
        Assert.False(result.Aborted);
    }

    [Fact]
    public async Task Sync_BadToken_IsFatalAndStopsTheRun()
    {
        // Arrange
        candidateClient
            .Setup(x => x.UpsertBatchAsync(It.IsAny<string>(), It.IsAny<BatchUpsertIntegrationCandidatesModel>()))
            .ThrowsAsync(new ApiException("nope", 401, string.Empty, new Dictionary<string, IEnumerable<string>>(), null));

        // Act
        var result = await NewClinicianService().Sync();

        // Assert
        Assert.True(result.Aborted);
    }
}
