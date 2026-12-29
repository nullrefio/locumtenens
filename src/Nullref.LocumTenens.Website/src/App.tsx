import { Suspense, lazy, useEffect } from 'react'
import type { ReactNode } from 'react'
import { Navigate, Outlet, Route, Routes, useLocation } from 'react-router-dom'
import { Header } from './components/Header'
import { Footer } from './components/Footer'
import { SectionLayout } from './components/SectionLayout'
import { SkeletonLines } from './components/ui'
import { LOGIN_PATH, useAuth } from './auth/auth'
import { trackPageView } from './lib/analytics'
import type { UserType } from './auth/auth'
import { CLINICIAN_NAV } from './pages/clinician/nav'
import { FACILITY_NAV } from './pages/facility/nav'

/*
 * Every route component is lazy-loaded (standards §26), so each page is its own chunk and
 * the first visit downloads only the shell plus the page it landed on. The pages use named
 * exports, hence the `.then` that re-exposes one as the module's default.
 */
const HomePage = lazy(() => import('./pages/HomePage').then((m) => ({ default: m.HomePage })))
const SearchPage = lazy(() => import('./pages/SearchPage').then((m) => ({ default: m.SearchPage })))
const SeoResultsPage = lazy(() =>
  import('./pages/SeoResultsPage').then((m) => ({ default: m.SeoResultsPage })),
)
const StatePage = lazy(() => import('./pages/StatePage').then((m) => ({ default: m.StatePage })))
const JobDetailPage = lazy(() =>
  import('./pages/JobDetailPage').then((m) => ({ default: m.JobDetailPage })),
)
const MarketStatePage = lazy(() => import('./pages/MarketStatePage').then((m) => ({ default: m.MarketStatePage })))
const MarketPage = lazy(() => import('./pages/MarketPage').then((m) => ({ default: m.MarketPage })))
const PayPage = lazy(() => import('./pages/PayPage').then((m) => ({ default: m.PayPage })))
const PayCalculatorPage = lazy(() =>
  import('./pages/PayPage').then((m) => ({ default: m.PayCalculatorPage })),
)
const NotFoundPage = lazy(() =>
  import('./pages/NotFoundPage').then((m) => ({ default: m.NotFoundPage })),
)
const FacilityDirectoryPage = lazy(() =>
  import('./pages/FacilityPages').then((m) => ({ default: m.FacilityDirectoryPage })),
)
const FacilityPage = lazy(() =>
  import('./pages/FacilityPages').then((m) => ({ default: m.FacilityPage })),
)
const ClinicianProfilePage = lazy(() =>
  import('./pages/ClinicianProfilePage').then((m) => ({ default: m.ClinicianProfilePage })),
)
const LocationDirectoryPage = lazy(() =>
  import('./pages/DirectoryPages').then((m) => ({ default: m.LocationDirectoryPage })),
)
const ProfessionDirectoryPage = lazy(() =>
  import('./pages/DirectoryPages').then((m) => ({ default: m.ProfessionDirectoryPage })),
)
const SpecialtyDirectoryPage = lazy(() =>
  import('./pages/DirectoryPages').then((m) => ({ default: m.SpecialtyDirectoryPage })),
)
const WalkthroughPage = lazy(() =>
  import('./pages/WalkthroughPage').then((m) => ({ default: m.WalkthroughPage })),
)
const AboutPage = lazy(() => import('./pages/StaticPages').then((m) => ({ default: m.AboutPage })))
const ContactPage = lazy(() =>
  import('./pages/StaticPages').then((m) => ({ default: m.ContactPage })),
)
const EmployersPage = lazy(() =>
  import('./pages/StaticPages').then((m) => ({ default: m.EmployersPage })),
)
const PrivacyPage = lazy(() =>
  import('./pages/StaticPages').then((m) => ({ default: m.PrivacyPage })),
)
const SitemapPage = lazy(() =>
  import('./pages/StaticPages').then((m) => ({ default: m.SitemapPage })),
)
const TermsPage = lazy(() => import('./pages/StaticPages').then((m) => ({ default: m.TermsPage })))
const NewsArticlePage = lazy(() =>
  import('./pages/NewsPage').then((m) => ({ default: m.NewsArticlePage })),
)
const NewsPage = lazy(() => import('./pages/NewsPage').then((m) => ({ default: m.NewsPage })))
const ForgotPasswordPage = lazy(() =>
  import('./pages/PasswordPages').then((m) => ({ default: m.ForgotPasswordPage })),
)
const ResetPasswordPage = lazy(() =>
  import('./pages/PasswordPages').then((m) => ({ default: m.ResetPasswordPage })),
)
const LocumAgencyPage = lazy(() =>
  import('./pages/AgencyPages').then((m) => ({ default: m.LocumAgencyPage })),
)
const LocumAgencyTeamPage = lazy(() =>
  import('./pages/AgencyPages').then((m) => ({ default: m.LocumAgencyTeamPage })),
)
const SolutionSuiteDetailPage = lazy(() =>
  import('./pages/SolutionSuitePages').then((m) => ({ default: m.SolutionSuiteDetailPage })),
)
const SolutionSuitePage = lazy(() =>
  import('./pages/SolutionSuitePages').then((m) => ({ default: m.SolutionSuitePage })),
)
const AwardsPage = lazy(() =>
  import('./pages/CompanyPages').then((m) => ({ default: m.AwardsPage })),
)
const CompaniesPage = lazy(() =>
  import('./pages/CompanyPages').then((m) => ({ default: m.CompaniesPage })),
)
const LeadershipPage = lazy(() =>
  import('./pages/CompanyPages').then((m) => ({ default: m.LeadershipPage })),
)
const AdvancedPractitionersPage = lazy(() =>
  import('./pages/ClinicianResourcePages').then((m) => ({ default: m.AdvancedPractitionersPage })),
)
const CareerCenterPage = lazy(() =>
  import('./pages/ClinicianResourcePages').then((m) => ({ default: m.CareerCenterPage })),
)
const OnlineExperiencePage = lazy(() =>
  import('./pages/ClinicianResourcePages').then((m) => ({ default: m.OnlineExperiencePage })),
)
const ResidentsPage = lazy(() =>
  import('./pages/ClinicianResourcePages').then((m) => ({ default: m.ResidentsPage })),
)
const ClinicianLoginPage = lazy(() =>
  import('./pages/clinician/LoginPage').then((m) => ({ default: m.ClinicianLoginPage })),
)
const ClinicianDashboardPage = lazy(() =>
  import('./pages/clinician/DashboardPage').then((m) => ({ default: m.ClinicianDashboardPage })),
)
const ClinicianApplicationsPage = lazy(() =>
  import('./pages/clinician/ApplicationsPage').then((m) => ({
    default: m.ClinicianApplicationsPage,
  })),
)
const ClinicianSavedJobsPage = lazy(() =>
  import('./pages/clinician/SavedJobsPage').then((m) => ({ default: m.ClinicianSavedJobsPage })),
)
const ClinicianAlertsPage = lazy(() =>
  import('./pages/clinician/AlertsPage').then((m) => ({ default: m.ClinicianAlertsPage })),
)
const ClinicianMessagesPage = lazy(() =>
  import('./pages/clinician/MessagesPage').then((m) => ({ default: m.ClinicianMessagesPage })),
)
const ClinicianApplyPage = lazy(() =>
  import('./pages/clinician/ApplyPage').then((m) => ({ default: m.ClinicianApplyPage })),
)
const ClinicianAccountPage = lazy(() =>
  import('./pages/clinician/AccountPage').then((m) => ({ default: m.ClinicianAccountPage })),
)
const ClinicianResumePage = lazy(() =>
  import('./pages/clinician/ResumePage').then((m) => ({ default: m.ClinicianResumePage })),
)
const ClinicianCredentialsPage = lazy(() =>
  import('./pages/clinician/CredentialsPage').then((m) => ({
    default: m.ClinicianCredentialsPage,
  })),
)
const ClinicianInterviewsPage = lazy(() =>
  import('./pages/clinician/InterviewsPage').then((m) => ({ default: m.ClinicianInterviewsPage })),
)
const ClinicianOffersPage = lazy(() =>
  import('./pages/clinician/OffersPage').then((m) => ({ default: m.ClinicianOffersPage })),
)
const FacilityLoginPage = lazy(() =>
  import('./pages/facility/LoginPage').then((m) => ({ default: m.FacilityLoginPage })),
)
const FacilityDashboardPage = lazy(() =>
  import('./pages/facility/DashboardPage').then((m) => ({ default: m.FacilityDashboardPage })),
)
const FacilityApplicationsPage = lazy(() =>
  import('./pages/facility/ApplicationsPage').then((m) => ({
    default: m.FacilityApplicationsPage,
  })),
)
const FacilityApplicationDetailPage = lazy(() =>
  import('./pages/facility/ApplicationDetailPage').then((m) => ({
    default: m.FacilityApplicationDetailPage,
  })),
)
const FacilityJobsPage = lazy(() =>
  import('./pages/facility/JobsPage').then((m) => ({ default: m.FacilityJobsPage })),
)
const FacilityJobEditPage = lazy(() =>
  import('./pages/facility/JobEditPage').then((m) => ({ default: m.FacilityJobEditPage })),
)
const FacilityMessagesPage = lazy(() =>
  import('./pages/facility/MessagesPage').then((m) => ({ default: m.FacilityMessagesPage })),
)
const FacilityAccountPage = lazy(() =>
  import('./pages/facility/AccountPage').then((m) => ({ default: m.FacilityAccountPage })),
)
const FacilityTemplatesPage = lazy(() =>
  import('./pages/facility/TemplatesPage').then((m) => ({ default: m.FacilityTemplatesPage })),
)
const FacilityTemplateEditPage = lazy(() =>
  import('./pages/facility/TemplateEditPage').then((m) => ({
    default: m.FacilityTemplateEditPage,
  })),
)
const FacilityAnalyticsPage = lazy(() =>
  import('./pages/facility/AnalyticsPage').then((m) => ({ default: m.FacilityAnalyticsPage })),
)
const AdminLayout = lazy(() =>
  import('./pages/admin/AdminLayout').then((m) => ({ default: m.AdminLayout })),
)
const AdminHirehubTab = lazy(() =>
  import('./pages/admin/AdminHirehubTab').then((m) => ({ default: m.AdminHirehubTab })),
)
const AdminTargetsTab = lazy(() =>
  import('./pages/admin/AdminTargetsTab').then((m) => ({ default: m.AdminTargetsTab })),
)

const LicensingPage = lazy(() =>
  import('./pages/licensing/LicensingPage').then((m) => ({ default: m.LicensingPage })),
)
const LicensingDisciplinePage = lazy(() =>
  import('./pages/licensing/LicensingDisciplinePage').then((m) => ({
    default: m.LicensingDisciplinePage,
  })),
)
const LicensingStatePage = lazy(() =>
  import('./pages/licensing/LicensingStatePage').then((m) => ({ default: m.LicensingStatePage })),
)

function ScrollToTop() {
  const { pathname } = useLocation()
  useEffect(() => {
    window.scrollTo(0, 0)
  }, [pathname])
  return null
}

/**
 * Gates a route on a session of the right *type*.
 *
 * The second check matters as much as the first: a signed-in facility user landing
 * on a clinician route is not authorized for it, and sending them to the clinician
 * login rather than silently rendering an empty page is what makes the two-sided
 * split legible. `?next=` carries them back afterwards.
 */
function Protected({ user, children }: { user: UserType; children: ReactNode }) {
  const { session } = useAuth()
  const location = useLocation()
  const next = `${location.pathname}${location.search}`
  const to = `${LOGIN_PATH[user]}?next=${encodeURIComponent(next)}`

  if (!session) return <Navigate to={to} replace />
  if (session.userType !== user) return <Navigate to={to} replace />
  return <>{children}</>
}

function ClinicianArea() {
  return (
    <Protected user="clinician">
      <SectionLayout title="Clinician" nav={CLINICIAN_NAV}>
        <Outlet />
      </SectionLayout>
    </Protected>
  )
}

function FacilityArea() {
  return (
    <Protected user="facility">
      <SectionLayout title="Facility" nav={FACILITY_NAV}>
        <Outlet />
      </SectionLayout>
    </Protected>
  )
}

/**
 * Reports a GA4 page_view on every route change, including the first render.
 *
 * The gtag snippet in index.html runs once per document; in a SPA that is once
 * per *visit*, not once per page, so `send_page_view` is off there and the view
 * is sent from here instead. Child route effects flush before this one, so a
 * page that sets its own document.title has already done so by the time we read it.
 */
function TrackPageViews() {
  const { pathname, search } = useLocation()
  useEffect(() => {
    trackPageView(pathname + search)
  }, [pathname, search])
  return null
}

function Layout() {
  // Logged-in users (clinician or facility) get no footer — the signed-in areas
  // have their own in-app navigation, and the marketing footer's links (sign up,
  // sign in, social) don't belong once someone is already authenticated.
  const { session } = useAuth()

  return (
    <div className="site">
      <ScrollToTop />
      <Header />
      {/* The one Suspense boundary for every lazy route. TrackPageViews sits inside it so a
          page_view is only reported once the page has actually rendered (and set its own
          title), exactly as before routes were lazy. */}
      <Suspense fallback={<RouteLoading />}>
        <TrackPageViews />
        <Outlet />
      </Suspense>
      {!session && <Footer />}
    </div>
  )
}

/**
 * Shown while a route's chunk downloads. Deliberately no heading: every page renders
 * exactly one `<h1>` of its own, and the smoke test counts them.
 */
function RouteLoading() {
  return (
    <div className="container" role="status" aria-live="polite" aria-label="Loading page">
      <SkeletonLines count={6} />
    </div>
  )
}

/**
 * Route order note. React Router v6 ranks static segments above dynamic ones, so
 * `/jobs` and `/about` win over `/:slug` without any manual ordering. The two
 * catch-all shapes at the bottom are what serve the SEO structure:
 *
 *   /:slug                          → /allergy-jobs, /nurse-practitioner-jobs
 *   /:slug/:stateSlug               → /allergy-jobs/arkansas
 *   /:s/:d/:st/:jobSegment          → /allergy-jobs/dnp/arkansas/job-4K9QXTA2
 *
 * The four-segment job URL matches LocumTenens's own, so existing inbound links
 * and indexed URLs survive the rebuild.
 */
export function AppRoutes() {
  return (
    <Routes>
      <Route element={<Layout />}>
        <Route index element={<HomePage />} />

        {/* Public */}
        <Route path="jobs" element={<SearchPage />} />
        <Route path="specialties" element={<SpecialtyDirectoryPage />} />
        <Route path="professions" element={<ProfessionDirectoryPage />} />
        <Route path="locations" element={<LocationDirectoryPage />} />
        <Route path="locations/:stateSlug" element={<StatePage />} />
        <Route path="facilities" element={<FacilityDirectoryPage />} />
        <Route path="facilities/solution-suite" element={<SolutionSuitePage />} />
        <Route path="facilities/solution-suite/:slug" element={<SolutionSuiteDetailPage />} />
        <Route path="locum-agency" element={<LocumAgencyPage />} />
        <Route path="locum-agency/:team" element={<LocumAgencyTeamPage />} />
        <Route path="online-experience" element={<OnlineExperiencePage />} />
        <Route path="career-center" element={<CareerCenterPage />} />
        <Route path="advanced-practitioners" element={<AdvancedPractitionersPage />} />
        <Route path="residents" element={<ResidentsPage />} />
        <Route path="about-us/senior-leadership" element={<LeadershipPage />} />
        <Route path="about-us/partner-companies" element={<CompaniesPage />} />
        <Route path="about-us/awards-recognition" element={<AwardsPage />} />
        <Route path="facilities/:slug" element={<FacilityPage />} />
        {/* A clinician's public profile — see ClinicianProfilePage's own header comment. */}
        <Route path="lt/:slug" element={<ClinicianProfilePage />} />
        {/* Rate Benchmarks. Explicit routes, so they sit above the :slug catch-alls; `pay` is also in
            seo.ts's RESERVED_SEGMENTS. `pay/:segment` is a specialty or a credential. */}
        {/* Market data: real public figures by state. `market` is in seo.ts's RESERVED_SEGMENTS. */}
        <Route path="market" element={<MarketPage />} />
        <Route path="market/:stateSlug" element={<MarketStatePage />} />
        <Route path="pay" element={<PayPage />} />
        <Route path="pay/calculator" element={<PayCalculatorPage />} />
        <Route path="pay/:segment" element={<PayPage />} />
        <Route path="pay/:segment/:stateSlug" element={<PayPage />} />
        <Route path="news" element={<NewsPage />} />
        <Route path="news/:slug" element={<NewsArticlePage />} />
        <Route path="employers" element={<EmployersPage />} />
        <Route path="walkthrough" element={<WalkthroughPage />} />
        <Route path="about" element={<AboutPage />} />
        <Route path="contact" element={<ContactPage />} />
        <Route path="privacy" element={<PrivacyPage />} />
        <Route path="terms" element={<TermsPage />} />
        <Route path="sitemap" element={<SitemapPage />} />
        {/* License Planner. Explicit routes, so they sit above the :slug catch-alls; `licensing` is
            also in seo.ts's RESERVED_SEGMENTS. */}
        <Route path="licensing" element={<LicensingPage />} />
        <Route path="licensing/:discipline" element={<LicensingDisciplinePage />} />
        <Route path="licensing/:discipline/:state" element={<LicensingStatePage />} />

        {/* Clinician */}
        <Route path="clinician/login" element={<ClinicianLoginPage mode="login" />} />
        <Route path="clinician/register" element={<ClinicianLoginPage mode="register" />} />
        {/* Anonymous, and siblings of the gated area rather than children of it —
            somebody who cannot sign in cannot get past `Protected`. */}
        <Route path="clinician/forgot-password" element={<ForgotPasswordPage user="clinician" />} />
        <Route path="clinician/reset-password" element={<ResetPasswordPage user="clinician" />} />
        <Route path="clinician" element={<ClinicianArea />}>
          <Route index element={<ClinicianDashboardPage />} />
          <Route path="applications" element={<ClinicianApplicationsPage />} />
          <Route path="interviews" element={<ClinicianInterviewsPage />} />
          <Route path="offers" element={<ClinicianOffersPage />} />
          <Route path="saved" element={<ClinicianSavedJobsPage />} />
          <Route path="alerts" element={<ClinicianAlertsPage />} />
          <Route path="resume" element={<ClinicianResumePage />} />
          <Route path="credentials" element={<ClinicianCredentialsPage />} />
          <Route path="messages" element={<ClinicianMessagesPage />} />
          <Route path="messages/:conversationId" element={<ClinicianMessagesPage />} />
          <Route path="apply/:referenceId" element={<ClinicianApplyPage />} />
          <Route path="account" element={<ClinicianAccountPage />} />
        </Route>

        {/* Facility */}
        <Route path="facility/login" element={<FacilityLoginPage mode="login" />} />
        <Route path="facility/register" element={<FacilityLoginPage mode="register" />} />
        {/* The seat-invitation link lands on the reset page with `?invitation=1`,
            which redeems the same token through the route that also activates the
            seat. */}
        <Route path="facility/forgot-password" element={<ForgotPasswordPage user="facility" />} />
        <Route path="facility/reset-password" element={<ResetPasswordPage user="facility" />} />
        <Route path="facility" element={<FacilityArea />}>
          <Route index element={<FacilityDashboardPage />} />
          <Route path="applications" element={<FacilityApplicationsPage />} />
          <Route path="applications/:applicationId" element={<FacilityApplicationDetailPage />} />
          <Route path="jobs" element={<FacilityJobsPage />} />
          <Route path="jobs/new" element={<FacilityJobEditPage />} />
          <Route path="jobs/:jobId" element={<FacilityJobEditPage />} />
          <Route path="templates" element={<FacilityTemplatesPage />} />
          <Route path="templates/new" element={<FacilityTemplateEditPage />} />
          <Route path="templates/:templateId" element={<FacilityTemplateEditPage />} />
          <Route path="analytics" element={<FacilityAnalyticsPage />} />
          <Route path="messages" element={<FacilityMessagesPage />} />
          <Route path="messages/:conversationId" element={<FacilityMessagesPage />} />
          <Route path="account" element={<FacilityAccountPage />} />
        </Route>

        {/* Site admins only. `Protected` keeps out everyone who is not a facility user; the layout
            then shows non-admins a notice, and the API refuses their requests either way. */}
        <Route
          path="admin"
          element={
            <Protected user="facility">
              <AdminLayout />
            </Protected>
          }
        >
          <Route index element={<Navigate to="hirehub" replace />} />
          <Route path="hirehub" element={<AdminHirehubTab />} />
          <Route path="targets" element={<AdminTargetsTab />} />
        </Route>

        {/* SEO — must stay last, below every static prefix above. */}
        <Route path=":slug/:disciplineSlug/:stateSlug/:jobSegment" element={<JobDetailPage />} />
        <Route path=":slug/:stateSlug" element={<SeoResultsPage />} />
        <Route path=":slug" element={<SeoResultsPage />} />

        <Route path="*" element={<NotFoundPage />} />
      </Route>
    </Routes>
  )
}
