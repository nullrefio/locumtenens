import type { Browser, BrowserContext, Page } from '@playwright/test'
import { mkdtempSync, rmSync, writeFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import path from 'node:path'
import { test, expect, fieldControl } from '../fixtures'

/**
 * The cross-role journey `smoke/flows.mjs` proved out by hand: a facility
 * recruiter and a clinician, signed in independently in two separate browser
 * contexts open at the same time, exactly like the real thing — post a job, a
 * clinician finds it, saves it, sets up an alert, applies, uploads a CV, the
 * facility sees the applicant, notes and messages them, moves them to
 * Interviewing, and the clinician reads the reply and sees the status change.
 *
 * This is the one file in this suite that has no therapy-board equivalent to
 * port from — the applicant pipeline, in-thread messaging tied to an
 * application, and saved-search alerts are all LocumTenens features with
 * nothing upstream to adapt (the therapy board's own "credential upload/download"
 * and "saved-search alert flow" are listed in its e2e/README.md as gaps it
 * never got around to). Structured as `test.describe.serial` because each step
 * genuinely depends on the state the previous one left behind, the same reason
 * `flows.mjs` is one script rather than N independent cases.
 *
 * Every run uses a fresh `Date.now().toString(36)` id baked into every
 * title/email/search name it creates, so it is safely re-runnable against a
 * live, kept server with no reset step — the same approach `flows.mjs` uses and
 * for the same reason.
 */

const RUN = Date.now().toString(36)
const jobTitle = `QA Pipeline Hospitalist ${RUN}`
const facilityEmail = `qa-facility-${RUN}@test.com`
const clinicianEmail = `qa-clinician-${RUN}@test.com`
const searchName = `QA alert ${RUN}`

function futureDate(daysFromNow: number) {
  return new Date(Date.now() + daysFromNow * 86_400_000).toISOString().slice(0, 10)
}

test.describe.serial('facility posts a job, a clinician applies, both sides work the pipeline', () => {
  let browser: Browser
  let facilityCtx: BrowserContext
  let clinicianCtx: BrowserContext
  let fp: Page
  let cp: Page
  let applicationHref: string | null = null

  test.beforeAll(async ({ browser: b }) => {
    browser = b
    facilityCtx = await browser.newContext()
    clinicianCtx = await browser.newContext()
    fp = await facilityCtx.newPage()
    cp = await clinicianCtx.newPage()
  })

  test.afterAll(async () => {
    await facilityCtx.close()
    await clinicianCtx.close()
  })

  test('facility: registers a new account', async () => {
    await fp.goto('/facility/register')
    await fieldControl(fp, 'First name').fill('Quinn')
    await fieldControl(fp, 'Last name').fill('Recruiter')
    await fieldControl(fp, 'Your job title').fill('Director of Provider Recruitment')
    await fieldControl(fp, 'Work email').fill(facilityEmail)
    await fieldControl(fp, 'Password').fill('TestPass123')
    await fieldControl(fp, 'Facility or organization name').fill(`QA Pipeline Medical Center ${RUN}`)
    await fieldControl(fp, 'City').fill('Austin')
    await fieldControl(fp, 'State').selectOption({ index: 1 })
    await fp.getByRole('button', { name: 'Create account' }).click()
    await expect(fp).toHaveURL('/facility', { timeout: 15_000 })
  })

  test('facility: posts a job', async () => {
    await fp.goto('/facility/jobs/new')
    await fieldControl(fp, 'Job title').fill(jobTitle)
    await fieldControl(fp, 'Specialty').selectOption({ index: 1 })
    await fieldControl(fp, 'Credential required').selectOption({ index: 1 })
    await fieldControl(fp, 'Duration type').selectOption({ index: 1 })
    await fieldControl(fp, 'State').selectOption({ index: 1 })
    await fieldControl(fp, 'City').fill('Austin')
    await fieldControl(fp, 'Summary').fill('Automated Playwright pipeline test — safe to ignore.')
    await fieldControl(fp, 'Start date').fill(futureDate(21))
    await fieldControl(fp, 'Length in weeks').fill('13')
    await fieldControl(fp, 'Rate').fill('120')
    await fp.getByRole('button', { name: 'Publish now' }).click()
    await expect(fp).toHaveURL('/facility/jobs', { timeout: 15_000 })
    // exact: true — see facility-flows.spec.ts's own note: the posting card's other
    // action links carry the title in their aria-label too.
    await expect(fp.getByRole('link', { name: jobTitle, exact: true })).toBeVisible({ timeout: 15_000 })
  })

  test('clinician: registers a new account', async () => {
    await cp.goto('/clinician/register')
    await fieldControl(cp, 'First name').fill('Casey')
    await fieldControl(cp, 'Last name').fill('Clinician')
    await fieldControl(cp, 'Email').fill(clinicianEmail)
    await fieldControl(cp, 'Password').fill('TestPass123')
    await fieldControl(cp, 'Your credential').selectOption({ index: 1 })
    await fieldControl(cp, 'Primary specialty').selectOption({ index: 1 })
    await fieldControl(cp, 'Where you are based').selectOption({ index: 1 })
    await cp.getByRole('button', { name: 'Create account' }).click()
    await expect(cp).toHaveURL('/clinician', { timeout: 15_000 })
  })

  test('clinician: search finds the new posting', async () => {
    await cp.goto(`/jobs?q=${encodeURIComponent(RUN)}`)
    await expect(cp.getByRole('link', { name: jobTitle })).toBeVisible({ timeout: 8_000 })
  })

  test('clinician: saves the job and sets up an alert for the search', async () => {
    const row = cp.locator('.job-row', { hasText: jobTitle })
    await row.locator('.save-btn').click()
    await expect(row.locator('.save-btn')).toHaveAttribute('aria-pressed', 'true')
    await cp.goto('/clinician/saved')
    await expect(cp.getByRole('link', { name: jobTitle })).toBeVisible({ timeout: 8_000 })

    await cp.goto(`/jobs?q=${encodeURIComponent(RUN)}`)
    await cp.getByRole('button', { name: 'Save this search' }).click()
    await cp.getByPlaceholder('Name this search').fill(searchName)
    await cp.getByRole('button', { name: 'Save', exact: true }).click()
    await cp.goto('/clinician/alerts')
    await expect(cp.getByText(searchName)).toBeVisible({ timeout: 8_000 })
  })

  test('clinician: applies to the job', async () => {
    await cp.goto(`/jobs?q=${encodeURIComponent(RUN)}`)
    await cp.getByRole('link', { name: jobTitle }).click()
    // The reference id is an alphanumeric code (e.g. "LWXU5IQ9"), not numeric
    // — it's generated server-side (see the front end's own AGENTS.md, "The SEO
    // routes are the product") and the mock's own numeric ids are a coincidence
    // of its simple shared counter, not a contract.
    await expect(cp).toHaveURL(/\/job-[A-Za-z0-9]+$/, { timeout: 8_000 })
    await cp.getByRole('link', { name: 'Apply now' }).click()
    await expect(cp).toHaveURL(/\/clinician\/apply\//, { timeout: 8_000 })
    await cp.getByRole('button', { name: 'Start from a draft' }).click()
    await cp.getByRole('button', { name: 'Submit application' }).click()
    await expect(cp).toHaveURL('/clinician/applications', { timeout: 15_000 })
    await expect(cp.getByRole('link', { name: jobTitle })).toBeVisible({ timeout: 8_000 })
  })

  test('clinician: uploads a CV and sees it parsed back', async () => {
    await cp.goto('/clinician/resume')
    const dir = mkdtempSync(path.join(tmpdir(), 'lt-e2e-'))
    const file = path.join(dir, 'pipeline-test-cv.txt')
    writeFileSync(file, `Playwright pipeline-test CV for run ${RUN}.\n\nWork history, education and skills go here.\n`)
    await cp.locator('input[type=file]').setInputFiles(file)
    // ResumePage.tsx is explicit that an empty section means "not extracted,"
    // not "not present" — either wording here means the upload round-tripped.
    await expect(cp.getByText(/Read \d+ entr|was saved, but nothing could be read/)).toBeVisible({
      timeout: 15_000,
    })
    rmSync(dir, { recursive: true, force: true })
  })

  test('facility: sees the new applicant on the board', async () => {
    await fp.goto('/facility/jobs')
    // `.posting-card`, not `<tr>` — JobsPage.tsx's postings list became a card
    // grid in the hiring-workflow port; see facility-flows.spec.ts's own note.
    const row = fp.locator('.posting-card', { hasText: jobTitle })
    await row.getByTitle('Applicants for this posting').click()
    // JobsPage.tsx links each row's applicant icon to
    // `/facility/applications?jobFilter=<jobId>` (a real, useful filter, not a
    // bug) — match the path only, not an exact URL, so this doesn't break the
    // moment that link carries a query string.
    await expect(fp).toHaveURL(/\/facility\/applications(\?|$)/, { timeout: 8_000 })

    const card = fp.locator('.board-card', { hasText: 'Casey Clinician' })
    await expect(card).toBeVisible({ timeout: 8_000 })
    applicationHref = await card.locator('a').getAttribute('href')
    expect(applicationHref, 'the applicant card should link to its detail page').toBeTruthy()
  })

  test('facility: opens the application, adds a note, and messages the applicant', async () => {
    await fp.goto(applicationHref!)
    await expect(fp.getByRole('heading', { name: 'Casey Clinician' })).toBeVisible({ timeout: 8_000 })

    // "Private note" is a plain heading, not a <label> — found by placeholder.
    await fp
      .getByPlaceholder('Screening notes, references chased, anything the next person needs to know.')
      .fill(`Screened by Playwright, run ${RUN}.`)
    await fp.getByRole('button', { name: 'Save note' }).click()
    await expect(fp.getByRole('button', { name: 'Saved' })).toBeVisible({ timeout: 8_000 })

    await fp.getByPlaceholder('Ask about availability, licensure or references…').fill('Are you available to start sooner?')
    await fp.getByRole('button', { name: 'Send message' }).click()
    await expect(fp).toHaveURL(/\/facility\/messages\//, { timeout: 15_000 })
    // A sent message shows up twice (the conversation-list preview and the
    // thread itself) — scope to the thread body or this is a strict-mode
    // violation. See this repo's own AGENTS.md.
    await expect(fp.locator('.msg-thread-body').getByText('Are you available to start sooner?')).toBeVisible({
      timeout: 8_000,
    })
  })

  test('facility: moves the applicant to Interviewing', async () => {
    await fp.goto(applicationHref!)
    await fp.getByLabel('Pipeline stage', { exact: true }).selectOption('Interviewing')
    await expect(fp.getByText('Last moved')).toBeVisible({ timeout: 8_000 })
    await expect(fp.getByLabel('Pipeline stage', { exact: true })).toHaveValue('Interviewing')
  })

  test('clinician: reads the facility message and replies', async () => {
    await cp.goto('/clinician/messages')
    await expect(cp.locator('.msg-thread-body').getByText('Are you available to start sooner?')).toBeVisible({
      timeout: 8_000,
    })
    await cp.locator('.msg-compose-input').fill('Yes, I can start the week of the 20th.')
    await cp.getByRole('button', { name: 'Send' }).click()
    await expect(cp.locator('.msg-thread-body').getByText('Yes, I can start the week of the 20th.')).toBeVisible({
      timeout: 8_000,
    })
  })

  test('clinician: sees the application move to Interviewing', async () => {
    await cp.goto('/clinician/applications')
    const row = cp.locator('.applicant', { hasText: jobTitle })
    await expect(row.getByText('Interviewing').first()).toBeVisible({ timeout: 8_000 })
  })

  test('facility: sees the clinician reply', async () => {
    await fp.goto('/facility/messages')
    await expect(fp.locator('.msg-thread-body').getByText('Yes, I can start the week of the 20th.')).toBeVisible({
      timeout: 8_000,
    })
  })
})
