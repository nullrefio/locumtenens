/**
 * The wire contract — aliases of the types generated from the API's committed OpenAPI
 * document (`openapi.json` -> `src/lib/api-schema.d.ts`, via `npm run generate:api`).
 *
 * Nothing that crosses the wire is written by hand here any more: every model type below is
 * `Schemas['<ApiModelName>']`, so a contract change shows up as a type error at build time
 * instead of at runtime. The friendlier names (`JobListItem` rather than `JobListModel`) are
 * kept so the pages do not churn. Never edit `api-schema.d.ts`; regenerate it.
 *
 * What stays hand-written, because it is not on the wire:
 * - the UI constants (`PIPELINE`, `JOB_STATUSES`, `CREDENTIAL_DOCUMENT_TYPES`,
 *   `INTERVIEW_MODES`, `INTERVIEW_MIN_SLOTS`/`INTERVIEW_MAX_SLOTS`, `FACILITY_ROLES`),
 *   typed against the generated enum unions so a renamed value fails to compile;
 * - `Paged<T>` / `Listed<T>`, generic views over the API's `*PaginatedResponseModel` /
 *   `*ListItemsModel` envelopes, derived from the generated `JobListModel` pair so their
 *   envelope fields still come from the contract;
 * - `FacilitySeat`, a UI synonym for `FacilityUserProfile`.
 *
 * Enums arrive as names rather than integers (`JsonStringEnumConverter`), so `CompUnit` is
 * `'Week'` and never `2`. The numeric values are contractual in the database, not on the
 * wire — never parse or compare against a number here.
 */

import type { components } from './api-schema'

type Schemas = components['schemas']

export type CompUnit = Schemas['CompUnitConstants']

/**
 * Five stages, and only five. Rejection and withdrawal are not stages — they are
 * exits, carried on their own flags, which is what keeps the pipeline board from
 * needing two dead columns. See DbEntity.JobApplicationStatus.
 */
export type ApplicationStatus = Schemas['JobApplicationStatusConstants']

export const PIPELINE: ApplicationStatus[] = ['New', 'Reviewed', 'Interviewing', 'Offer', 'Hired']

export type Discipline = Schemas['DisciplineModel']

export type Specialty = Schemas['SpecialtyModel']

export type StateInfo = Schemas['StateModel']

export type RegionInfo = Schemas['RegionModel']

export type JobTypeInfo = Schemas['JobTypeModel']

export type NewsArticleListItem = Schemas['NewsArticleListModel']

export type NewsArticle = Schemas['NewsArticleModel']

/**
 * A posting's place in the publishing workflow. See DbEntity.JobStatus.
 *
 * Only `Published` is visible to the public search; the facility's own list
 * (`/jobs/mine`) returns every one of these, which is the point — a draft a
 * recruiter has not finished is precisely the posting they came back for.
 */
export type JobStatus = Schemas['JobStatusConstants']

/** The order the facility's status filter and its analytics chart list them in. */
export const JOB_STATUSES: JobStatus[] = ['Draft', 'Published', 'Paused', 'Filled', 'Closed']

export type JobListItem = Schemas['JobListModel']

export type Job = Schemas['JobModel']

export type Facet = Schemas['JobFacetModel']

export type Facets = Schemas['JobFacetsModel']

/** One page of a paginated search: the API's `*PaginatedResponseModel` envelope around `T`. */
export type Paged<T> = Omit<Schemas['JobListModelPaginatedResponseModel'], 'items'> & { items: T[] }

/**
 * An unpaged list: the API's `*ListItemsModel` envelope around `T`. There is no total on
 * the wire — use `items.length`.
 */
export type Listed<T> = Omit<Schemas['JobListModelListItemsModel'], 'items'> & { items: T[] }

export type TokenResult = Schemas['TokenResultModel']

export type ClinicianProfile = Schemas['ClinicianModel']

/* ------------------------------------------------- documents / parsed resume */

/**
 * Document kinds, on the wire as names (see the note at the top of this file) so
 * adding a kind never renumbers anything a client already stored.
 *
 * `Resume` is the only one the parser runs against and the only one the CV page
 * uploads; the rest are the credentialing packet, stored and listed and never
 * read inside. See `CREDENTIAL_DOCUMENT_TYPES` below for the list the credentials
 * page offers, which is this one minus `Resume`.
 */
export type DocumentType = Schemas['DocumentTypeConstants']

export type ClinicianDocument = Schemas['ClinicianDocumentModel']

/** One row from any of the thirteen free-form parsed sections. */
export type ParsedItem = Schemas['ClinicianParsedItemModel']

export type ParsedEmployment = Schemas['ClinicianEmploymentModel']

export type ParsedEducation = Schemas['ClinicianEducationModel']

export type ParsedSkill = Schemas['ClinicianSkillModel']

export type ParsedLanguage = Schemas['ClinicianLanguageModel']

export type ParsedReference = Schemas['ClinicianDocumentReferenceModel']

export type ParsedStateLicense = Schemas['ClinicianStateLicenseModel']

/** Everything one resume parse produced, in one response. */
export type ParsedResume = Schemas['ParsedResumeModel']

/**
 * A clinician's public profile page — the LinkedIn-style read served at `/lt/{slug}`.
 * Deliberately narrower than `ClinicianProfile`: no email, phone or identifying numbers, and
 * the fetch behind it carries no bearer token at all.
 */
export type ClinicianPublicProfile = Schemas['ClinicianPublicProfileModel']

export type FacilityUserProfile = Schemas['FacilityUserModel']

export type FacilityInfo = Schemas['FacilityModel']

export type ApplicationListItem = Schemas['JobApplicationListModel']

export type ApplicationDetail = Schemas['JobApplicationModel']

export type ClinicianApplication = Schemas['ClinicianApplicationModel']

export type StatusCount = Schemas['ApplicationStatusCountModel']

export type ClinicianDashboard = Schemas['ClinicianDashboardModel']

export type FacilityJobCount = Schemas['FacilityJobApplicationCountModel']

export type FacilityDashboard = Schemas['FacilityDashboardModel']

export type ConversationParticipant = Schemas['ConversationParticipantModel']

export type MessageItem = Schemas['MessageModel']

export type ConversationSummary = Schemas['ConversationListModel']

export type Conversation = Schemas['ConversationModel']

export type SavedSearch = Schemas['SavedSearchModel']

export type JobActionIds = Schemas['ClinicianJobActionIdsModel']

/* ------------------------------------------------------------- credentials */

/**
 * Whether anyone has checked the license, not whether the clinician believes it
 * is good. `Verified` is the only value a facility is shown — see
 * `ApplicantCredentials` below, whose shape is that rule made visible.
 */
export type LicenseStatus = Schemas['LicenseStatusConstants']

/** Where a reference request has got to. See DbEntity.ReferenceStatus. */
export type ReferenceStatus = Schemas['ReferenceStatusConstants']

/**
 * The credentialing packet, in the order a facility asks for it. `Resume` is
 * absent on purpose: the API answers 400 for a resume uploaded here, because a
 * resume belongs on the CV page where it is parsed.
 */
export const CREDENTIAL_DOCUMENT_TYPES: { value: DocumentType; label: string }[] = [
  { value: 'StateLicense', label: 'State license' },
  { value: 'DeaCertificate', label: 'DEA certificate' },
  { value: 'CurriculumVitae', label: 'Formatted CV' },
  { value: 'MalpracticeHistory', label: 'Malpractice history' },
  { value: 'TaxW9', label: 'IRS Form W-9' },
  { value: 'Immunization', label: 'Immunization record' },
  { value: 'Certification', label: 'Board certification' },
]

export type ClinicianLicense = Schemas['ClinicianLicenseModel']

export type ClinicianLicenseWrite = Schemas['CreateClinicianLicenseModel']

export type ClinicianReference = Schemas['ClinicianReferenceModel']

export type ClinicianReferenceWrite = Schemas['CreateClinicianReferenceModel']

export type CredentialDocument = Schemas['CredentialDocumentModel']

/** One unmet check on the completeness meter. `label` is what the API named it. */
export type ProfileGap = Schemas['ProfileGapModel']

export type ProfileCompleteness = Schemas['ProfileCompletenessModel']

/** Everything a facility is entitled to see of an applicant's credentials. */
export type ApplicantCredentials = Schemas['ApplicantCredentialModel']

/* -------------------------------------------------------------- interviews */

export type InterviewMode = Schemas['InterviewModeConstants']

export type InterviewStatus = Schemas['InterviewStatusConstants']

export const INTERVIEW_MODES: { value: InterviewMode; label: string }[] = [
  { value: 'Phone', label: 'Phone' },
  { value: 'Video', label: 'Video call' },
  { value: 'OnSite', label: 'On site' },
]

/** The API refuses fewer than two or more than five proposed times. */
export const INTERVIEW_MIN_SLOTS = 2
export const INTERVIEW_MAX_SLOTS = 5

export type InterviewSlot = Schemas['InterviewSlotModel']

/** The facility's view of a round. Carries the private facility note. */
export type Interview = Schemas['InterviewModel']

/**
 * The clinician's view of the same round. A different shape rather than the same
 * one with a field blanked: the facility's note has no place on it at all.
 */
export type ClinicianInterview = Schemas['ClinicianInterviewModel']

export type InterviewSlotWrite = Schemas['InterviewSlotRequestModel']

export type ProposeInterviewWrite = Schemas['ProposeInterviewModel']

/* ------------------------------------------------------------------ offers */

export type OfferStatus = Schemas['OfferStatusConstants']

/** The facility's view. `recordedStatus` is what is stored; `status` is today's truth. */
export type Offer = Schemas['OfferModel']

/** The clinician's view. Never includes a draft, and carries no `recordedStatus`. */
export type ClinicianOffer = Schemas['ClinicianOfferModel']

export type OfferWrite = Schemas['CreateOfferModel']

/* ----------------------------------------------------------- job templates */

export type JobTemplateListItem = Schemas['JobTemplateListModel']

export type JobTemplate = Schemas['JobTemplateModel']

export type JobTemplateWrite = Schemas['CreateJobTemplateModel']

/**
 * Every field is an override of the template's own value, so all of them are
 * optional except the start date — a template cannot carry one, because a
 * reusable skeleton with a fixed start date stops being reusable the day after.
 */
export type CreateJobFromTemplateWrite = Schemas['CreateJobFromTemplateModel']

/* ------------------------------------------------------------- team seats */

/**
 * What a seat may do. Enforced in the service layer and never carried in the
 * token — see `FacilityUserRole`. The UI hides what a `Viewer` cannot do, but
 * the API refusing it is the real rule.
 */
export type FacilityUserRole = Schemas['FacilityUserRoleConstants']

export const FACILITY_ROLES: { value: FacilityUserRole; label: string; description: string }[] = [
  { value: 'Admin', label: 'Admin', description: 'Everything, including seats and billing details.' },
  { value: 'Recruiter', label: 'Recruiter', description: 'Post jobs, move applicants, schedule and offer.' },
  { value: 'HiringManager', label: 'Hiring manager', description: 'Move applicants, schedule and offer.' },
  { value: 'Viewer', label: 'Viewer', description: 'Read-only. Cannot change anything.' },
]

/**
 * A seat at a facility. The API returns the same model for "my profile" and for
 * every seat on the list, so this is a name for the role it is playing rather
 * than a different shape.
 */
export type FacilitySeat = FacilityUserProfile

export type InviteSeatWrite = Schemas['InviteFacilityUserModel']

/* ------------------------------------------------------- admin: HireHub */

export type HirehubConnection = Schemas['AdminHirehubConnectionModel']
export type HirehubConnectionTest = Schemas['AdminHirehubTestModel']
export type HirehubConnectionWrite = Schemas['UpdateHirehubConnectionModel']
export type HirehubSync = Schemas['AdminHirehubSyncModel']
export type HirehubSyncStage = Schemas['AdminHirehubStageModel']
export type HirehubSyncStatus = Schemas['HirehubSyncStatusConstants']

/* ---------------------------------------------------------------- analytics */

export type ApplicationSource = Schemas['ApplicationSourceConstants']

export type AnalyticsJobStatus = Schemas['AnalyticsJobStatusModel']

export type AnalyticsFunnelStage = Schemas['AnalyticsFunnelStageModel']

export type AnalyticsWeek = Schemas['AnalyticsWeekModel']

export type AnalyticsSource = Schemas['AnalyticsSourceModel']

export type AnalyticsTopJob = Schemas['AnalyticsTopJobModel']

export type AnalyticsBreakdown = Schemas['AnalyticsBreakdownModel']

export type AnalyticsConversion = Schemas['AnalyticsConversionModel']

export type HiringAnalytics = Schemas['HiringAnalyticsModel']

/* ----------------------------------------------------------------- rate benchmarks */

export type RateBenchmarkLevel = Schemas['RateBenchmarkLevelConstants']

export type RateBand = Schemas['RateBandConstants']

export type RateBenchmark = Schemas['RateBenchmarkModel']

export type NpiCheck = Schemas['NpiCheckModel']

export type NpiCheckStatus = Schemas['NpiCheckStatusConstants']

export type MarketBrief = Schemas['MarketBriefModel']

export type MarketTarget = Schemas['MarketTargetModel']

export type RateTrend = Schemas['RateTrendModel']

export type RateTrendPoint = Schemas['RateTrendPointModel']

export type PayCalculatorInput = Schemas['PayCalculatorInputModel']

export type PayCalculatorResult = Schemas['PayCalculatorResultModel']

export type PerDiem = Schemas['PerDiemModel']

export type RateCheckQuery = Schemas['RateCheckQueryModel']

export type RateCheck = Schemas['RateCheckModel']

export type UnderpricedJob = Schemas['UnderpricedJobModel']

/** Real public market data (`/market`). Every response carries the sources its figures came from. */
export type MarketSource = Schemas['MarketSourceModel']

export type MarketProfession = Schemas['MarketProfessionModel']

export type MarketMetric = Schemas['MarketMetricConstants']

export type StateMetric = Schemas['StateMetricModel']

export type StateMetricPoint = Schemas['StateMetricPointModel']

export type PostingsIndex = Schemas['PostingsIndexModel']

export type PostingsIndexSeries = Schemas['PostingsIndexSeriesModel']

export type ShortagePay = Schemas['ShortagePayModel']

export type ShortagePayPoint = Schemas['ShortagePayPointModel']

export type ShortageDiscipline = Schemas['ShortageDisciplineConstants']

export type CountyShortage = Schemas['CountyShortageModel']

export type CountyShortagePoint = Schemas['CountyShortagePointModel']

export type LocationInsight = Schemas['LocationInsightModel']

export type LocationShortage = Schemas['LocationShortageModel']

export type Projection = Schemas['ProjectionModel']

export type ProjectionPoint = Schemas['ProjectionPointModel']

export type PayContext = Schemas['PayContextModel']

export type StateBuyers = Schemas['StateBuyersModel']

export type CountBand = Schemas['CountBandModel']

export type FacilityMarket = Schemas['FacilityMarketModel']

export type BuyerTargets = Schemas['BuyerTargetsModel']

export type BuyerHospital = Schemas['BuyerHospitalModel']

export type BuyerNursingHome = Schemas['BuyerNursingHomeModel']
