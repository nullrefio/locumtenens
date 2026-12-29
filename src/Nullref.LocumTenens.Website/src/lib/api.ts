import type {
  ApplicantCredentials,
  ApplicationDetail,
  ApplicationListItem,
  ApplicationStatus,
  ClinicianApplication,
  ClinicianDashboard,
  ClinicianDocument,
  ClinicianInterview,
  ClinicianLicense,
  ClinicianLicenseWrite,
  ClinicianOffer,
  ClinicianProfile,
  ClinicianPublicProfile,
  ClinicianReference,
  ClinicianReferenceWrite,
  Conversation,
  ConversationSummary,
  CreateJobFromTemplateWrite,
  CredentialDocument,
  Discipline,
  DocumentType,
  Facets,
  FacilityDashboard,
  FacilityInfo,
  FacilitySeat,
  FacilityUserProfile,
  FacilityUserRole,
  HiringAnalytics,
  HirehubConnection,
  HirehubConnectionTest,
  HirehubConnectionWrite,
  HirehubSync,
  Interview,
  InviteSeatWrite,
  Job,
  JobActionIds,
  JobListItem,
  JobStatus,
  JobTemplate,
  JobTemplateListItem,
  JobTemplateWrite,
  JobTypeInfo,
  Listed,
  MessageItem,
  NewsArticle,
  NewsArticleListItem,
  Offer,
  OfferWrite,
  Paged,
  ParsedResume,
  PayCalculatorInput,
  PayCalculatorResult,
  PerDiem,
  PostingsIndex,
  ProfileCompleteness,
  ProposeInterviewWrite,
  MarketBrief,
  PayContext,
  StateBuyers,
  FacilityMarket,
  BuyerTargets,
  Projection,
  MarketMetric,
  MarketProfession,
  MarketSource,
  MarketTarget,
  NpiCheck,
  RateBenchmark,
  RateCheck,
  RateCheckQuery,
  RateTrend,
  RegionInfo,
  SavedSearch,
  Specialty,
  ShortagePay,
  ShortageDiscipline,
  CountyShortage,
  LocationInsight,
  StateInfo,
  StateMetric,
  TokenResult,
  UnderpricedJob,
} from './types'
import type { components } from './api-schema'

type Schemas = components['schemas']

/**
 * Relative by default, so the same bundle works behind the Vite dev proxy and
 * behind nginx in production with no CORS negotiation and no build-time host.
 */
const BASE = (import.meta.env?.VITE_API_URL as string | undefined) ?? '/api/v1'

/**
 * A failed request. `fieldErrors` carries the API's per-field validation messages, keyed
 * by field name (as the API spells it), whichever of the two validation shapes produced
 * them — see `readFailure`. Empty when the failure was not about a field.
 */
export class ApiError extends Error {
  readonly status: number
  readonly fieldErrors: Record<string, string[]>

  constructor(status: number, message: string, fieldErrors: Record<string, string[]> = {}) {
    super(message)
    this.status = status
    this.fieldErrors = fieldErrors
  }
}

/**
 * Fired when an *authenticated* request comes back 401, 403 or 423. The AuthProvider
 * listens for it and clears the session. 423 Locked is the API's "this token is no longer
 * valid — sign in again" (its `InvalidTokenException`), so it is the same as a 401 here.
 * A wrong password on the login form is never authenticated, so it never triggers this —
 * otherwise a failed sign-in would bounce the user off the page they are standing on.
 */
export const UNAUTHORIZED_EVENT = 'locumtenens:unauthorized'

const SIGN_IN_AGAIN = new Set([401, 403, 423])

function notifyUnauthorized() {
  if (typeof window !== 'undefined') window.dispatchEvent(new Event(UNAUTHORIZED_EVENT))
}

type ErrorMessageBody = Schemas['ErrorMessageResponseModel']
type UnprocessableBody = Schemas['UnprocessableEntityResponseModel']

/**
 * The error bodies the API sends, as far as this client reads them:
 *
 * - `ErrorMessageResponseModel` (409, 400 from `BadRequestException`) — user-facing text on
 *   `errorMessage`;
 * - `UnprocessableEntityResponseModel` (422, service-level validation) — `errors` maps each
 *   field to `FieldErrorModel[]`, each with a `message`;
 * - ASP.NET's `ValidationProblemDetails` (400 from `[ApiController]` model validation, not in
 *   the OpenAPI document) — `errors` maps each field to plain strings;
 * - 401/403/404/429 carry only `title`.
 *
 * An array of `{ field, message }` is accepted too, so a server-side change of envelope
 * degrades to a readable message rather than a blank one.
 */
type ErrorBody = Partial<Pick<ErrorMessageBody, 'errorMessage' | 'title'>> & {
  errors?: UnprocessableBody['errors'] | Record<string, string[]> | { field?: string; message?: string }[]
}

/** Flattens either validation shape to `{ field: [message, ...] }`. Exported for tests. */
export function fieldErrorsFrom(errors: ErrorBody['errors']): Record<string, string[]> {
  const result: Record<string, string[]> = {}
  if (!errors || typeof errors !== 'object') return result
  const add = (field: string, message: unknown) => {
    const text =
      typeof message === 'string'
        ? message
        : message && typeof message === 'object' && 'message' in message
          ? String((message as { message: unknown }).message ?? '')
          : ''
    if (text) (result[field] ??= []).push(text)
  }
  if (Array.isArray(errors)) {
    for (const item of errors) add(item?.field ?? '', item)
  } else {
    for (const [field, messages] of Object.entries(errors)) {
      for (const message of Array.isArray(messages) ? messages : [messages]) add(field, message)
    }
  }
  return result
}

/**
 * The one place a failed response is handled: signs the user out on 401/403/423 when the
 * request carried a token, and turns the body into an `ApiError`.
 */
async function readFailure(
  res: Response,
  authenticated: boolean,
  fallback?: string,
  adminRoute = false,
): Promise<ApiError> {
  // A 403 from an Admin route is a refused action (not a site admin, or the flag was revoked
  // after sign-in), not a dead token, so it must not sign the person out the way a 403 from the
  // portals does. A 401 or 423 still means the token itself is no good.
  const endsSession = SIGN_IN_AGAIN.has(res.status) && !(adminRoute && res.status === 403)
  if (authenticated && endsSession) notifyUnauthorized()

  let message = fallback ?? `Request failed with status ${res.status}`
  let fieldErrors: Record<string, string[]> = {}
  try {
    const body = (await res.json()) as ErrorBody
    fieldErrors = fieldErrorsFrom(body.errors)
    const firstFieldError = Object.values(fieldErrors)[0]?.[0]
    if (!fallback) {
      if (body.errorMessage) message = body.errorMessage
      else if (firstFieldError) message = firstFieldError
      else if (body.title) message = body.title
    }
  } catch {
    // not JSON — keep the status-based message
  }
  return new ApiError(res.status, message, fieldErrors)
}

async function send<T>(path: string, init: RequestInit = {}): Promise<T> {
  const headers: Record<string, string> = {
    'Content-Type': 'application/json',
    ...((init.headers as Record<string, string> | undefined) ?? {}),
  }

  const res = await fetch(`${BASE}${path}`, { ...init, headers })

  if (!res.ok) {
    throw await readFailure(
      res,
      Boolean(headers.Authorization),
      undefined,
      path.startsWith('/admin/'),
    )
  }

  if (res.status === 204) return undefined as T
  return (await res.json()) as T
}

/**
 * Multipart upload. Deliberately does NOT go through `send`: setting
 * `Content-Type` by hand on a FormData body omits the multipart boundary the
 * browser generates, and the API answers 400 for every file. Letting fetch set
 * the header is the whole trick.
 */
async function sendForm<T>(path: string, form: FormData, token: string): Promise<T> {
  const res = await fetch(`${BASE}${path}`, { method: 'POST', body: form, headers: bearer(token) })

  if (!res.ok) throw await readFailure(res, true)

  if (res.status === 204) return undefined as T
  return (await res.json()) as T
}

const get = <T>(path: string, token?: string) => send<T>(path, token ? { headers: bearer(token) } : {})

const post = <T>(path: string, body?: unknown, token?: string) =>
  send<T>(path, {
    method: 'POST',
    body: body === undefined ? undefined : JSON.stringify(body),
    headers: token ? bearer(token) : undefined,
  })

const put = <T>(path: string, body?: unknown, token?: string) =>
  send<T>(path, {
    method: 'PUT',
    body: body === undefined ? undefined : JSON.stringify(body),
    headers: token ? bearer(token) : undefined,
  })

const del = <T>(path: string, token?: string) =>
  send<T>(path, { method: 'DELETE', headers: token ? bearer(token) : undefined })

function bearer(token: string): Record<string, string> {
  return { Authorization: `Bearer ${token}` }
}

/* ------------------------------------------------------------------ lookups */

/* ---------------------------------------------------------------------- news */

export interface NewsQuery {
  search?: string
  pageNumber?: number
  pageSize?: number
  order?: string
}

export const searchNews = (query: NewsQuery) =>
  get<Paged<NewsArticleListItem>>(`/news${toQueryString(query)}`)
export const fetchNewsArticle = (slug: string) => get<NewsArticle>(`/news/${encodeURIComponent(slug)}`)

export const fetchDisciplines = () => get<Listed<Discipline>>('/data/discipline')
export const fetchSpecialties = () => get<Listed<Specialty>>('/data/specialty')
export const fetchStates = () => get<Listed<StateInfo>>('/data/state')
export const fetchRegions = () => get<Listed<RegionInfo>>('/data/region')
export const fetchJobTypes = () => get<Listed<JobTypeInfo>>('/data/job-type')

/* --------------------------------------------------------------------- jobs */

/**
 * Query-string parameters for `/jobs/search` and `/jobs/mine`. The sort goes as `order`
 * (`field,direction`), which is what the API's `PagingCriteriaModel` binds — it was sent as
 * `orderBy` until 2026-09, which the API silently ignored, so no sort ever reached it.
 */
export interface JobQuery {
  search?: string
  /**
   * A place to measure from: a city, a "city, state" pair, or a ZIP. The API
   * geocodes it and turns it into a radius search — it is not a text match on the
   * posting's city column, which is why a ZIP works here at all.
   */
  city?: string
  /**
   * Sent together or not at all — the API rejects one without the other. When
   * they are present the API skips geocoding `city` entirely, so a URL that
   * already carries coordinates re-runs the same search exactly.
   */
  latitude?: number
  longitude?: number
  /** Miles. Needs an origin: coordinates, or a `city` the API can geocode. */
  radiusMiles?: number
  specialtyFilter?: string[]
  disciplineFilter?: string[]
  stateFilter?: string[]
  regionFilter?: string[]
  jobTypeFilter?: string[]
  facilityFilter?: string[]
  /** Facility-side only. The public search returns published postings whatever this says. */
  statusFilter?: JobStatus[]
  compUnitFilter?: string
  compValueMin?: number | null
  compValueMax?: number | null
  durationWeeksMin?: number | null
  durationWeeksMax?: number | null
  /** ISO date (yyyy-mm-dd). Facility-side filters on the posting's own start date. */
  startDateFrom?: string
  startDateTo?: string
  postedDateFrom?: string
  isTelehealth?: boolean
  /** Only postings in a county with a live HRSA primary care shortage designation. */
  shortageArea?: boolean
  pageNumber?: number
  pageSize?: number
  order?: string
}

/**
 * List filters expand into **repeated query keys** (`?stateFilter=a&stateFilter=b`),
 * which is what the API's `List<Guid>` binder reads. Comma-joining them produces a
 * silently empty filter rather than an error — a bug that only shows up the first
 * time someone ticks two boxes.
 *
 * Generic over the query shape rather than typed to `JobQuery`: every read on this
 * client builds its filters the same way, and the old signature forced an
 * `as JobQuery` cast at each of the other call sites that TypeScript stopped
 * accepting the moment two query models disagreed about what `statusFilter` holds.
 */
export function toQueryString<T extends object>(query: T): string {
  const sp = new URLSearchParams()
  for (const [key, value] of Object.entries(query as Record<string, unknown>)) {
    if (value === undefined || value === null || value === '') continue
    if (Array.isArray(value)) {
      for (const item of value) if (item) sp.append(key, String(item))
    } else {
      sp.set(key, String(value))
    }
  }
  const qs = sp.toString()
  return qs ? `?${qs}` : ''
}

export const searchJobs = (query: JobQuery) => get<Paged<JobListItem>>(`/jobs/search${toQueryString(query)}`)
export const fetchFeaturedJobs = (take = 8) => get<Listed<JobListItem>>(`/jobs/featured?take=${take}`)
export const fetchFacets = () => get<Facets>('/jobs/facets')
export const fetchJob = (jobId: string) => get<Job>(`/jobs/${jobId}`)
export const fetchJobByReference = (referenceId: string) => get<Job>(`/jobs/reference/${encodeURIComponent(referenceId)}`)
export const fetchRelatedJobs = (jobId: string, take = 6) => get<Listed<JobListItem>>(`/jobs/${jobId}/related?take=${take}`)

export const fetchMyJobs = (token: string, query: JobQuery) =>
  get<Paged<JobListItem>>(`/jobs/mine${toQueryString(query)}`, token)

/**
 * The facility's own read of one posting, whatever its status.
 *
 * The edit screen cannot use `fetchJob`: a draft that has never been published
 * 404s on the public route, and that is precisely the posting a recruiter came
 * back to finish.
 */
export const fetchMyJob = (token: string, jobId: string) => get<Job>(`/jobs/mine/${jobId}`, token)

/**
 * The job editor's form state and the body of `POST /jobs` / `PUT /jobs/{id}` (the API's
 * `CreateJobModel` and `UpdateJobModel` are the same shape). `Required<>` because the form
 * always holds every field — the contract lets a caller omit the optional ones, and the
 * editor never does.
 */
export type JobWrite = Required<Schemas['CreateJobModel']>

export const createJob = (token: string, model: JobWrite) => post<Job>('/jobs', model, token)
export const updateJob = (token: string, jobId: string, model: JobWrite) => put<Job>(`/jobs/${jobId}`, model, token)
export const deleteJob = (token: string, jobId: string) => del<void>(`/jobs/${jobId}`, token)

/** Moves one posting through the publishing workflow. The API decides which moves are legal. */
export const setJobStatus = (token: string, jobId: string, status: JobStatus) =>
  post<Job>(`/jobs/${jobId}/status/${status}`, undefined, token)

/**
 * Moves several postings at once. The result says how many actually changed and
 * names the ones that did not, because a bulk action that silently skips rows is
 * indistinguishable from one that worked.
 */
export const setBulkJobStatus = (token: string, jobIds: string[], status: JobStatus) =>
  post<Schemas['BulkJobStatusResultModel']>(
    '/jobs/bulk-status',
    { jobIds, status },
    token,
  )

/** Copies a posting into a fresh draft. Nothing links the copy back to the original. */
export const duplicateJob = (token: string, jobId: string) =>
  post<Job>(`/jobs/${jobId}/duplicate`, undefined, token)

/* ---------------------------------------------------------------- facility */

export const fetchFacility = (facilityId: string) => get<FacilityInfo>(`/facility/${facilityId}`)
export const fetchFacilityBySlug = (slug: string) => get<FacilityInfo>(`/facility/slug/${encodeURIComponent(slug)}`)
export const fetchMyFacility = (token: string) => get<FacilityInfo>('/facility/mine', token)
export const updateMyFacility = (token: string, model: Record<string, unknown>) =>
  put<FacilityInfo>('/facility/mine', model, token)

export const fetchFacilityContacts = (facilityId: string) =>
  get<Listed<FacilityUserProfile>>(`/facility-user/contacts/${facilityId}`)

/* --------------------------------------------------------------- clinician */

export const registerClinician = (model: Record<string, unknown>) =>
  post<TokenResult>('/clinician/register', model)
export const loginClinician = (email: string, password: string) =>
  post<TokenResult>('/clinician/login', { email, password })

export const fetchClinicianProfile = (token: string) => get<ClinicianProfile>('/clinician/profile', token)
/** Public — no token. Backs the `/lt/{slug}` profile page. */
export const fetchClinicianPublicProfile = (slug: string) =>
  get<ClinicianPublicProfile>(`/clinician/profile/slug/${encodeURIComponent(slug)}`)
export const updateClinicianProfile = (token: string, model: Record<string, unknown>) =>
  put<ClinicianProfile>('/clinician/profile', model, token)
export const changeClinicianPassword = (token: string, currentPassword: string, newPassword: string) =>
  put<void>('/clinician/password', { currentPassword, newPassword }, token)

export const fetchJobActionIds = (token: string) => get<JobActionIds>('/clinician/jobs/action-ids', token)
export const fetchSavedJobs = (token: string) => get<Listed<JobListItem>>('/clinician/jobs/saved', token)
export const saveJob = (token: string, jobId: string) => put<void>(`/clinician/jobs/${jobId}/save`, undefined, token)
export const unsaveJob = (token: string, jobId: string) => del<void>(`/clinician/jobs/${jobId}/save`, token)
export const applyToJob = (token: string, jobId: string, text: string) =>
  post<void>(`/clinician/jobs/${jobId}/apply`, { text }, token)
export const withdrawApplication = (token: string, jobId: string) =>
  put<void>(`/clinician/jobs/${jobId}/withdraw`, undefined, token)

/* ------------------------------------------- clinician documents / resume */

export const fetchClinicianDocuments = (token: string) =>
  get<Listed<ClinicianDocument>>('/clinician-document', token)

export const fetchParsedResume = (token: string) =>
  get<ParsedResume>('/clinician-document/resume/parsed', token)

/**
 * Uploads a resume and returns what came out of it. One request rather than
 * upload-then-fetch, so the page never shows an empty CV in between.
 */
export const uploadClinicianResume = (token: string, file: File) => {
  const form = new FormData()
  form.append('file', file)
  return sendForm<ParsedResume>('/clinician-document/resume', form, token)
}

export const reparseClinicianDocument = (token: string, clinicianDocumentId: string) =>
  put<ParsedResume>(`/clinician-document/${clinicianDocumentId}/reparse`, undefined, token)

export const deleteClinicianDocument = (token: string, clinicianDocumentId: string) =>
  del<void>(`/clinician-document/${clinicianDocumentId}`, token)

/**
 * Downloads a document. A plain `<a href>` cannot carry the bearer token, so the
 * bytes are fetched and handed to a temporary object URL instead.
 *
 * Takes the two fields it needs rather than a whole `ClinicianDocument`, so the
 * credentials page can pass a `CredentialDocument` to the same content route —
 * there is one document table behind both pages and one way to read the bytes.
 */
export async function downloadClinicianDocument(
  token: string,
  document_: Pick<ClinicianDocument, 'clinicianDocumentId' | 'fileName'>,
): Promise<void> {
  const res = await fetch(`${BASE}/clinician-document/${document_.clinicianDocumentId}/content`, {
    headers: bearer(token),
  })
  if (!res.ok) throw await readFailure(res, true, `Could not download ${document_.fileName}`)

  const blob = await res.blob()
  const url = URL.createObjectURL(blob)
  const anchor = document.createElement('a')
  anchor.href = url
  anchor.download = document_.fileName
  document.body.appendChild(anchor)
  anchor.click()
  anchor.remove()
  // Revoked on the next tick rather than immediately: Safari cancels a download
  // whose object URL is released in the same frame as the click.
  setTimeout(() => URL.revokeObjectURL(url), 0)
}

/* ---------------------------------------------------------- facility user */

export const registerFacilityUser = (model: Record<string, unknown>) =>
  post<TokenResult>('/facility-user/register', model)
export const loginFacilityUser = (email: string, password: string) =>
  post<TokenResult>('/facility-user/login', { email, password })

export const fetchFacilityUserProfile = (token: string) => get<FacilityUserProfile>('/facility-user/profile', token)
export const updateFacilityUserProfile = (token: string, model: Record<string, unknown>) =>
  put<FacilityUserProfile>('/facility-user/profile', model, token)
export const changeFacilityUserPassword = (token: string, currentPassword: string, newPassword: string) =>
  put<void>('/facility-user/password', { currentPassword, newPassword }, token)

/* ------------------------------------------------------------ applications */

export interface ApplicationQuery {
  statusFilter?: ApplicationStatus[]
  jobFilter?: string
  isUnread?: boolean
  isWithdrawn?: boolean
  isArchived?: boolean
  /** Licensed in the job's state OR eligible through a compact; separate from the "licensed today" filter (LP-D8). */
  compactEligible?: boolean
  search?: string
  pageNumber?: number
  pageSize?: number
  order?: string
}

export const fetchApplications = (token: string, query: ApplicationQuery) =>
  get<Paged<ApplicationListItem>>(`/application${toQueryString(query)}`, token)

export const fetchApplication = (token: string, applicationId: string) =>
  get<ApplicationDetail>(`/application/${applicationId}`, token)

/**
 * Downloads an applicant's current resume. Routed through the application rather
 * than the clinician document endpoint — a facility has no route to read a
 * clinician's documents directly, only the ones attached to an application it
 * owns. Same object-URL trick as `downloadClinicianDocument`.
 *
 * The real file name comes back on `Content-Disposition` (the API sets it via
 * `fileDownloadName`), since the application detail model carries no file name
 * of its own. `fallbackName` — the applicant's name — is only what shows if that
 * header is ever missing.
 */
export async function downloadApplicationResume(token: string, applicationId: string, fallbackName: string): Promise<void> {
  const res = await fetch(`${BASE}/application/${applicationId}/resume`, {
    headers: bearer(token),
  })
  if (!res.ok) throw await readFailure(res, true, `Could not download the resume for ${fallbackName}`)

  const disposition = res.headers.get('content-disposition') ?? ''
  const match = /filename\*?=(?:UTF-8'')?"?([^";]+)"?/i.exec(disposition)
  const fileName = match ? decodeURIComponent(match[1]) : `${fallbackName} resume`

  const blob = await res.blob()
  const url = URL.createObjectURL(blob)
  const anchor = document.createElement('a')
  anchor.href = url
  anchor.download = fileName
  document.body.appendChild(anchor)
  anchor.click()
  anchor.remove()
  setTimeout(() => URL.revokeObjectURL(url), 0)
}

export const updateApplicationStatus = (
  token: string,
  applicationId: string,
  status: ApplicationStatus,
  facilityNote?: string | null,
) =>
  // A null note means "leave it"; an empty string means "clear it". Dragging a
  // card between columns must send null, or it wipes the recruiter's note.
  put<ApplicationDetail>(`/application/${applicationId}`, { status, facilityNote: facilityNote ?? null }, token)

export const updateApplicationArchived = (token: string, applicationId: string, isArchived: boolean) =>
  put<ApplicationDetail>(`/application/${applicationId}/archive?isArchived=${isArchived}`, undefined, token)

export const fetchFacilityDashboard = (token: string) =>
  get<FacilityDashboard>('/application/facility/dashboard', token)

export const fetchClinicianApplications = (token: string) =>
  get<Listed<ClinicianApplication>>('/application/clinician', token)

export const fetchClinicianDashboard = (token: string) =>
  get<ClinicianDashboard>('/application/clinician/dashboard', token)

/* --------------------------------------------------------------- messages */

export const fetchConversations = (token: string, includeArchived = false) =>
  get<Listed<ConversationSummary>>(`/message/conversation?includeArchived=${includeArchived}`, token)

export const fetchConversation = (token: string, conversationId: string) =>
  get<Conversation>(`/message/conversation/${conversationId}`, token)

export const createConversation = (
  token: string,
  model: Schemas['CreateConversationModel'],
) => post<Conversation>('/message/conversation', model, token)

export const sendMessage = (token: string, conversationId: string, body: string) =>
  post<MessageItem>(`/message/conversation/${conversationId}`, { body }, token)

export const markConversationRead = (token: string, conversationId: string) =>
  put<Conversation>(`/message/conversation/${conversationId}/read`, undefined, token)

export const setConversationArchived = (token: string, conversationId: string, isArchived: boolean) =>
  put<void>(`/message/conversation/${conversationId}/archive?isArchived=${isArchived}`, undefined, token)

/** The header badge's count. The API wraps it as `{ "count": n }` (`UnreadCountModel`). */
export const fetchUnreadCount = async (token: string): Promise<number> =>
  (await get<Schemas['UnreadCountModel']>('/message/unread-count', token)).count

/* ---------------------------------------------------------- saved searches */

export const fetchSavedSearches = (token: string) => get<Listed<SavedSearch>>('/saved-search', token)

export const createSavedSearch = (token: string, name: string, query: JobQuery, alertsEnabled = true) =>
  post<SavedSearch>('/saved-search', { name, query, alertsEnabled }, token)

export const updateSavedSearch = (
  token: string,
  savedSearchId: string,
  name: string,
  query: JobQuery,
  alertsEnabled: boolean,
) => put<SavedSearch>(`/saved-search/${savedSearchId}`, { name, query, alertsEnabled }, token)

export const deleteSavedSearch = (token: string, savedSearchId: string) =>
  del<void>(`/saved-search/${savedSearchId}`, token)

export const fetchSavedSearchResults = (token: string, savedSearchId: string) =>
  get<Paged<JobListItem>>(`/saved-search/${savedSearchId}/results`, token)

/* --------------------------------------------------- clinician credentials */

/*
 * Every route here is self-only and carries no clinician id — the caller is the
 * bearer token. The one exception is `fetchApplicantCredentials`, which is about
 * somebody else and is therefore the only one that names them.
 */

export const fetchClinicianLicenses = (token: string) =>
  get<Listed<ClinicianLicense>>('/clinician-credential/license', token)

export const createClinicianLicense = (token: string, model: ClinicianLicenseWrite) =>
  post<ClinicianLicense>('/clinician-credential/license', model, token)

export const updateClinicianLicense = (token: string, licenseId: string, model: ClinicianLicenseWrite) =>
  put<ClinicianLicense>(`/clinician-credential/license/${licenseId}`, model, token)

export const deleteClinicianLicense = (token: string, licenseId: string) =>
  del<void>(`/clinician-credential/license/${licenseId}`, token)

export const fetchClinicianReferences = (token: string) =>
  get<Listed<ClinicianReference>>('/clinician-credential/reference', token)

export const createClinicianReference = (token: string, model: ClinicianReferenceWrite) =>
  post<ClinicianReference>('/clinician-credential/reference', model, token)

export const updateClinicianReference = (token: string, referenceId: string, model: ClinicianReferenceWrite) =>
  put<ClinicianReference>(`/clinician-credential/reference/${referenceId}`, model, token)

export const deleteClinicianReference = (token: string, referenceId: string) =>
  del<void>(`/clinician-credential/reference/${referenceId}`, token)

/** Asks the referee for a reference and moves the record to Contacted. */
export const requestClinicianReference = (token: string, referenceId: string) =>
  post<ClinicianReference>(`/clinician-credential/reference/${referenceId}/request`, undefined, token)

export const fetchCredentialDocuments = (token: string) =>
  get<Listed<CredentialDocument>>('/clinician-credential/document', token)

/**
 * Uploads a credentialing document. Goes through `sendForm` for the same reason
 * the resume upload does — a hand-set `Content-Type` drops the multipart boundary
 * and every file comes back 400.
 *
 * The parser is never run here. A resume is rejected by the API with a message
 * pointing at the CV page, which is where it gets parsed.
 */
export const uploadCredentialDocument = (token: string, file: File, documentType: DocumentType) => {
  const form = new FormData()
  form.append('file', file)
  form.append('documentType', documentType)
  return sendForm<CredentialDocument>('/clinician-credential/document', form, token)
}

export const deleteCredentialDocument = (token: string, clinicianDocumentId: string) =>
  del<void>(`/clinician-credential/document/${clinicianDocumentId}`, token)

/** Recomputed on every call and stored nowhere, so it is never stale. */
export const fetchProfileCompleteness = (token: string) =>
  get<ProfileCompleteness>('/clinician-credential/profile-completeness', token)

/** Verified licenses and responded references only, and only for the facility's own applicants. */
export const fetchApplicantCredentials = (token: string, clinicianId: string) =>
  get<ApplicantCredentials>(`/clinician-credential/applicant/${clinicianId}`, token)

/* ------------------------------------------------------------- interviews */

export const fetchApplicationInterviews = (token: string, applicationId: string) =>
  get<Listed<Interview>>(`/interview/application/${applicationId}`, token)

export const fetchUpcomingInterviews = (token: string, take = 25) =>
  get<Listed<Interview>>(`/interview/upcoming?take=${take}`, token)

export const proposeInterview = (token: string, applicationId: string, model: ProposeInterviewWrite) =>
  post<Interview>(`/interview/application/${applicationId}`, model, token)

/** A fresh set of times, clearing whatever was confirmed. Mode and the rest are optional overrides. */
export const rescheduleInterview = (token: string, interviewId: string, model: Partial<ProposeInterviewWrite>) =>
  post<Interview>(`/interview/${interviewId}/reschedule`, model, token)

export const cancelInterview = (token: string, interviewId: string, facilityNote: string | null) =>
  post<Interview>(`/interview/${interviewId}/cancel`, { facilityNote }, token)

export const completeInterview = (token: string, interviewId: string, facilityNote: string | null) =>
  post<Interview>(`/interview/${interviewId}/complete`, { facilityNote }, token)

export const markInterviewNoShow = (token: string, interviewId: string, facilityNote: string | null) =>
  post<Interview>(`/interview/${interviewId}/no-show`, { facilityNote }, token)

export const fetchClinicianInterviews = (token: string) =>
  get<Listed<ClinicianInterview>>('/interview/clinician', token)

export const selectInterviewSlot = (
  token: string,
  interviewId: string,
  interviewSlotId: string,
  clinicianNote: string | null,
) => post<ClinicianInterview>(`/interview/${interviewId}/select-slot`, { interviewSlotId, clinicianNote }, token)

export const declineInterview = (token: string, interviewId: string, clinicianNote: string | null) =>
  post<ClinicianInterview>(`/interview/${interviewId}/decline`, { clinicianNote }, token)

/* ----------------------------------------------------------------- offers */

export const fetchApplicationOffers = (token: string, applicationId: string) =>
  get<Listed<Offer>>(`/offer/application/${applicationId}`, token)

/** Creates a draft. The clinician cannot see it until `extendOffer`. */
export const createOffer = (token: string, applicationId: string, model: OfferWrite) =>
  post<Offer>(`/offer/application/${applicationId}`, model, token)

export const extendOffer = (token: string, offerId: string) =>
  post<Offer>(`/offer/${offerId}/extend`, undefined, token)

export const rescindOffer = (token: string, offerId: string) =>
  post<Offer>(`/offer/${offerId}/rescind`, undefined, token)

export const fetchClinicianOffers = (token: string) => get<Listed<ClinicianOffer>>('/offer/clinician', token)

export const acceptOffer = (token: string, offerId: string, clinicianResponseNote: string | null) =>
  post<ClinicianOffer>(`/offer/${offerId}/accept`, { clinicianResponseNote }, token)

export const declineOffer = (token: string, offerId: string, clinicianResponseNote: string | null) =>
  post<ClinicianOffer>(`/offer/${offerId}/decline`, { clinicianResponseNote }, token)

/* ---------------------------------------------------------- job templates */

export interface JobTemplateQuery {
  search?: string
  disciplineFilter?: string[]
  specialtyFilter?: string[]
  jobTypeFilter?: string[]
  stateFilter?: string[]
  pageNumber?: number
  pageSize?: number
  order?: string
}

export const fetchJobTemplates = (token: string, query: JobTemplateQuery) =>
  get<Paged<JobTemplateListItem>>(`/job-template${toQueryString(query)}`, token)

export const fetchJobTemplate = (token: string, templateId: string) =>
  get<JobTemplate>(`/job-template/${templateId}`, token)

export const createJobTemplate = (token: string, model: JobTemplateWrite) =>
  post<JobTemplate>('/job-template', model, token)

export const updateJobTemplate = (token: string, templateId: string, model: JobTemplateWrite) =>
  put<JobTemplate>(`/job-template/${templateId}`, model, token)

export const deleteJobTemplate = (token: string, templateId: string) =>
  del<void>(`/job-template/${templateId}`, token)

/**
 * Creates a posting from a template. Nothing links the two afterwards, so editing
 * the template later never rewrites a job already made from it.
 */
export const createJobFromTemplate = (token: string, templateId: string, model: CreateJobFromTemplateWrite) =>
  post<Job>(`/job-template/${templateId}/create-job`, model, token)

/* ------------------------------------------------------------- team seats */

/*
 * Every seat route below except the list is Admin-only, and that is decided in the
 * service from the caller's own seat — the bearer token carries only the coarse
 * `facility` role. The UI hides what a Viewer cannot do; the API refusing it is
 * what actually enforces it.
 */

export const fetchFacilitySeats = (token: string) => get<Listed<FacilitySeat>>('/facility-user/seats', token)

export const inviteFacilitySeat = (token: string, model: InviteSeatWrite) =>
  post<FacilitySeat>('/facility-user/seats', model, token)

export const updateFacilitySeatRole = (token: string, facilityUserId: string, role: FacilityUserRole) =>
  put<FacilitySeat>(`/facility-user/seats/${facilityUserId}/role`, { role }, token)

/** Deactivates the seat rather than deleting it, so everything they created stays attributed. */
export const deactivateFacilitySeat = (token: string, facilityUserId: string) =>
  del<void>(`/facility-user/seats/${facilityUserId}`, token)

/* ------------------------------------------------------ admin (site admins) */

/*
 * The Admin area belongs to seats with the `isSiteAdmin` flag. Every route below answers 403
 * to anyone else, decided in the API service from the caller's own seat; the bearer token only
 * carries the coarse `facility` role. `canAccessAdmin` is the UI's courtesy version of that
 * rule, and `readFailure` is told these are Admin routes so that 403 does not end the session.
 */

/**
 * Whether to offer the Admin section. Takes anything with the flag - the session, or a profile -
 * and is true only for an explicit `true`, so a session stored before the flag existed sees no
 * link until the person signs in again.
 */
export function canAccessAdmin(who: { isSiteAdmin?: boolean } | null | undefined): boolean {
  return who?.isSiteAdmin === true
}

/** A sync that has been asked for and has not finished: the screen polls while there is one. */
export function isHirehubSyncActive(sync: Pick<HirehubSync, 'status'> | null | undefined): boolean {
  return sync?.status === 'Queued' || sync?.status === 'Running'
}

export const fetchHirehubConnection = (token: string) =>
  get<HirehubConnection>('/admin/hirehub/connection', token)

/** Leave `apiToken` out to change only the on/off switch and keep the saved token. */
export const saveHirehubConnection = (token: string, model: HirehubConnectionWrite) =>
  put<HirehubConnection>('/admin/hirehub/connection', model, token)

/** Answers with the connection as it now stands (no token, `canSync` false). */
export const removeHirehubToken = (token: string) =>
  del<HirehubConnection>('/admin/hirehub/connection/token', token)

/** A failed test is the answer (`succeeded: false`), not an HTTP error. */
export const testHirehubConnection = (token: string) =>
  post<HirehubConnectionTest>('/admin/hirehub/connection/test', undefined, token)

/** Only queues the run (202); a background worker on the API does the sending. */
export const startHirehubSync = (token: string, fullSync: boolean) =>
  post<HirehubSync>('/admin/hirehub/sync', { fullSync }, token)

/** The most recent syncs, newest first. */
export const fetchHirehubSyncs = (token: string) =>
  get<Listed<HirehubSync>>('/admin/hirehub/sync', token).then((r) => [...(r.items ?? [])])

/* ------------------------------------------------------- password recovery */

/*
 * One behavior behind two front doors. `PasswordService` looks the address up in
 * both login-able tables and reads the account off the token when it is redeemed,
 * so a clinician resetting their password and a facility user resetting theirs are
 * the same request server-side. The API still exposes it under both controllers,
 * because somebody who has forgotten their clinician password should not be sent to
 * a URL with `facility-user` in it — so the path is picked from which portal the
 * page belongs to, and nothing else.
 */

const passwordBase = (userType: 'clinician' | 'facility') =>
  userType === 'clinician' ? '/clinician' : '/facility-user'

/** Answers identically whether or not the address is on file, so it cannot enumerate accounts. */
export const requestPasswordReset = (userType: 'clinician' | 'facility', email: string) =>
  post<void>(`${passwordBase(userType)}/password/forgot`, { email })

export const resetPassword = (
  userType: 'clinician' | 'facility',
  email: string,
  token: string,
  newPassword: string,
) => post<void>(`${passwordBase(userType)}/password/reset`, { email, token, newPassword })

/**
 * Accepting a seat invitation redeems the same kind of token as a reset, but it
 * also activates the seat — which is why it is its own route rather than the
 * client deciding they are the same request.
 */
export const acceptSeatInvitation = (email: string, token: string, newPassword: string) =>
  post<void>('/facility-user/invitation/accept', { email, token, newPassword })

/* --------------------------------------------------------------- analytics */

export interface AnalyticsQuery {
  /** `YYYY-MM-DD`. Defaults to 90 days back; the window is capped at 730 days. */
  from?: string
  to?: string
  disciplineFilter?: string[]
  specialtyFilter?: string[]
  stateFilter?: string[]
  jobFilter?: string[]
  topCount?: number
}

export const fetchHiringAnalytics = (token: string, query: AnalyticsQuery) =>
  get<HiringAnalytics>(`/analytics/hiring${toQueryString(query)}`, token)

/* ------------------------------------------------------------ license planner */

/*
 * HAND-WRITTEN until `npm run generate:api` is re-run against the API that carries the License
 * Planner (Features/LicensePlanner). When `api-schema.d.ts` gains LicensePathConstants,
 * CompactKindConstants, CompactMemberStatusConstants, LicenseStateResultModel,
 * LicensePlanResultModel, LicensureCompactModel(+MemberModel), StateLicensingRequirementModel and
 * LicensePlanQueryModel, replace the declarations below with `Schemas[...]` aliases the way
 * types.ts does for every other model. Enums arrive as names, dates as `yyyy-MM-dd`.
 */

export type LicensePath =
  | 'AlreadyLicensed'
  | 'CoveredByMultistate'
  | 'CompactPrivilege'
  | 'CompactExpedited'
  | 'StandardApplication'
  | 'NotAvailable'

export type CompactKind = 'MultistateLicense' | 'ExpeditedLicense' | 'PracticePrivilege'

export type CompactMemberStatus = 'Enacted' | 'Implementing' | 'Issuing' | 'Withdrawn'

export interface LicensureCompactMember {
  stateAbbr: string
  stateName: string
  status: CompactMemberStatus
  effectiveDate?: string | null
  notes?: string | null
  sourceUrl: string
  asOfDate: string
}

export interface LicensureCompact {
  code: string
  name: string
  kind: CompactKind
  description?: string | null
  officialUrl: string
  sourceUrl: string
  asOfDate: string
  disciplineSlugs: string[]
  members: LicensureCompactMember[]
}

export interface StateLicensingRequirement {
  boardName: string
  boardUrl: string
  applicationFeeUsd?: number | null
  typicalProcessingDaysLow?: number | null
  typicalProcessingDaysHigh?: number | null
  temporaryLicenseAvailable: boolean | null
  requiresJurisprudenceExam: boolean | null
  requiresFingerprints: boolean | null
  notes?: string | null
  sourceUrl: string
  asOfDate: string
  /** Only on the single-state read; empty when nested in a planner result. */
  compactRoutes?: LicensureCompact[]
}

export interface LicenseStateResult {
  stateId: string
  stateAbbr: string
  stateName: string
  stateSlug: string
  path: LicensePath
  reasons: string[]
  compactCode?: string | null
  compactName?: string | null
  compactNotes?: string | null
  possibleIfHomeStateIsMember: boolean
  requirement?: StateLicensingRequirement | null
  asOfDate?: string | null
}

export interface LicensePlanResult {
  disciplineSlug: string
  disciplineName: string
  homeStateAbbr?: string | null
  results: LicenseStateResult[]
}

export interface LicensePlanQuery {
  disciplineSlug: string
  heldStateAbbrs: string[]
  homeStateAbbr?: string | null
}

/** `Job` once the API sends `licensePathForCaller` (null signed out, or not a clinician). */
export type JobWithLicensePath = Job & { licensePathForCaller?: LicensePath | null }

export const fetchLicensingCompacts = (disciplineSlug?: string) =>
  get<Listed<LicensureCompact>>(`/licensing/compact${toQueryString({ disciplineSlug })}`)

export const fetchLicensingRequirement = (disciplineSlug: string, stateSlug: string) =>
  get<StateLicensingRequirement>(`/licensing/requirement${toQueryString({ disciplineSlug, stateSlug })}`)

/** Anonymous; nothing is stored. Rate-limited server side. */
export const evaluateLicensePlan = (query: LicensePlanQuery) =>
  post<LicensePlanResult>('/licensing/evaluate', query)

/** The signed-in clinician's own plan, built from their license rows. */
export const fetchMyLicensePlan = (token: string, disciplineSlug: string) =>
  get<LicensePlanResult>(`/licensing/mine${toQueryString({ disciplineSlug })}`, token)

/* ----------------------------------------------------------------- rate benchmarks */

/** What to benchmark. Any may be left out; with none given it is the whole board. */
export interface RateBenchmarkQuery {
  disciplineSlug?: string
  specialtySlug?: string
  stateSlug?: string
  /** Left out, the API uses the unit with the most postings in the market. */
  compUnit?: Schemas['CompUnitConstants']
}

/** Anonymous. A market with too few postings answers `hasData: false`, never zeros. */
export const fetchRateBenchmark = (query: RateBenchmarkQuery) =>
  get<RateBenchmark>(`/pay/benchmark${toQueryString(query)}`)

/** Anonymous. Read from the last stored registry snapshot; `available: false` carries the reason in `note`. */
export const fetchMarketBrief = (query: { specialtySlug: string; state?: string }) =>
  get<MarketBrief>(`/market-intel/brief${toQueryString(query)}`)

/** Site admins only (the API refuses everyone else). An unreachable registry answers an empty list. */
export const fetchMarketTargets = (token: string, query: { specialtySlug: string; state: string; count?: number }) =>
  get<{ items: MarketTarget[] }>(`/market-intel/targets${toQueryString(query)}`, token)

/** The clinician's stored NPI result. Never contacts the registry. */
export const fetchNpiCheck = (token: string) => get<NpiCheck>('/npi-check', token)

/** Checks the clinician's NPI against the registry now. `registryReachable: false` means nothing was recorded. */
export const runNpiCheck = (token: string) => post<NpiCheck>('/npi-check', undefined, token)

export const fetchRateTrend = (query: RateBenchmarkQuery & { weeks?: number }) =>
  get<RateTrend>(`/pay/trend${toQueryString(query)}`)

/** Anonymous POST that stores nothing. Gross amounts only. */
export const calculatePay = (input: PayCalculatorInput) => post<PayCalculatorResult>('/pay/calculate', input)

/** 404 for a state with no federal rate (Alaska, Hawaii and the territories). */
export const fetchPerDiem = (stateSlug: string, city?: string) =>
  get<PerDiem>(`/pay/per-diem${toQueryString({ stateSlug, city })}`)

/** Facility seats only: where a proposed pay rate falls against advertised pay. */
export const checkRate = (token: string, query: RateCheckQuery) => post<RateCheck>('/pay/check', query, token)

/** Facility seats only: open postings priced below the typical range. */
export const fetchUnderpriced = (token: string) => get<Listed<UnderpricedJob>>('/pay/underpriced', token)

// ------------------------------------------------------------------ market data (public, anonymous)

/** Every public source behind the market panels: publisher, as-of, licence, link. */
export const fetchMarketSources = () => get<Listed<MarketSource>>('/market-data/sources')

/** The professions the market pages offer. */
export const fetchMarketProfessions = () => get<Listed<MarketProfession>>('/market-data/professions')

/** One measure for every state. `profession` and `year` apply to `ProjectedAdequacy` only. */
export const fetchStateMetric = (query: { metric: MarketMetric; profession?: string; year?: number }) =>
  get<StateMetric>(`/market-data/state${toQueryString(query)}`)

/** The Indeed Hiring Lab postings index, weekly; one sector or every healthcare sector. */
export const fetchPostingsIndex = (sector?: string) =>
  get<PostingsIndex>(`/market-data/postings-index${toQueryString({ sector })}`)

/** Per state: real projected adequacy, real staff wage and the demo postings on this board. */
export const fetchShortagePay = (query: { profession: string; year?: number }) =>
  get<ShortagePay>(`/market-data/shortage-pay${toQueryString(query)}`)

/** Every county of one state with its HRSA shortage designation for one discipline (primary care by default). */
export const fetchCountyShortage = (query: { state: string; discipline?: ShortageDiscipline }) =>
  get<CountyShortage>(`/market-data/county-shortage${toQueryString(query)}`)

/** What the public data says about the county one posting is in. Anonymous. */
export const fetchLocationInsight = (jobReferenceId: string) =>
  get<LocationInsight>(`/market-data/location${toQueryString({ jobReferenceId })}`)

/** HRSA's supply and demand projection for one profession, 2023 to 2038; the state is optional (left out, the country). */
export const fetchProjection = (query: { profession: string; state?: string }) =>
  get<Projection>(`/market-data/projection${toQueryString(query)}`)

/** Contract labor at hospitals and agency hours at nursing homes in one state, counted without names. Anonymous. */
export const fetchStateBuyers = (state: string) => get<StateBuyers>(`/market-data/state-buyers${toQueryString({ state })}`)

/** The signed-in facility's own market from public data (V10). Facility sign-in only. */
export const fetchFacilityMarket = (token: string) => get<FacilityMarket>('/analytics/market', token)

/** Hospitals by contract labor and nursing homes by agency share for one state, lined up with the registry's employers. Site admins only. */
export const fetchBuyerTargets = (token: string, query: { state: string; specialtySlug?: string; count?: number }) =>
  get<BuyerTargets>(`/market-intel/buyer-targets${toQueryString(query)}`, token)

/** BLS staff wage beside the board's advertised pay for the same market, on one hourly axis. Anonymous. */
export const fetchPayContext = (query: { specialtySlug?: string; disciplineSlug?: string; stateSlug?: string }) =>
  get<PayContext>(`/pay/context${toQueryString(query)}`)
