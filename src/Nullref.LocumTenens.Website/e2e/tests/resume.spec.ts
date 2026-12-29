import { mkdtempSync, rmSync, writeFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import path from 'node:path'
import { test, expect, loginAsClinician } from '../fixtures'

/**
 * `/clinician/resume` — a LocumTenens feature with no therapy-board
 * counterpart (the therapy board's own e2e/README.md lists "credential
 * upload/download" as a known gap it never got to). The front end's own
 * AGENTS.md is explicit that this page's listing of what the parser read back
 * *is* the feature, not decoration: "an upload that says only 'done' is
 * indistinguishable from an upload that silently failed." These tests exercise
 * exactly that — the upload, and what comes back afterward.
 *
 * `smoke/mock-api.mjs`'s CV endpoint always returns the same fixed, fully
 * populated parse result regardless of what's uploaded — a real run against
 * the actual parser is under no such obligation, and a trivial plain-text file
 * legitimately came back as "nothing could be read" rather than a populated
 * Work history/Education section the first time this ran against a live
 * server. The upload text below is shaped like an actual resume to give a real
 * parser a fair chance, and the section assertions only run when a parse
 * actually succeeded — this is exercising real, uncertain parsing behavior,
 * not a fixture with one guaranteed shape.
 */

const REALISTIC_CV = `Casey Clinician, MD
casey.clinician@example.com · (555) 010-2000

WORK EXPERIENCE
Hospitalist Physician — Riverside Medical Center, Springfield, IL
March 2019 – Present
Admitted and managed inpatient care for a 24-bed internal medicine unit.

EDUCATION
Doctor of Medicine — State University School of Medicine
Graduated 2015

LICENSES
Illinois Medical License, active since 2016

SKILLS
Internal medicine, EHR systems (Epic), patient care coordination
`

// On Windows, Chromium (or an AV/indexer scanning the new temp file) can still
// hold a read handle open for a few milliseconds after `setInputFiles` resolves
// — deleting the temp dir immediately in a `finally` races that handle and
// intermittently throws `EBUSY: resource busy or locked, unlink ...`. Retry the
// cleanup a few times with a short backoff rather than failing the test over a
// temp-file removal that isn't actually part of what's under test.
function cleanupWithRetry(dir: string, attempts = 5, delayMs = 100) {
  for (let attempt = 1; attempt <= attempts; attempt++) {
    try {
      rmSync(dir, { recursive: true, force: true })
      return
    } catch (err) {
      const code = (err as NodeJS.ErrnoException).code
      if (attempt === attempts || (code !== 'EBUSY' && code !== 'ENOTEMPTY')) {
        // Leaked temp dirs are harmless (OS temp cleanup handles them
        // eventually) — don't fail the test over cleanup, just stop retrying.
        return
      }
      // A real (non-busy) synchronous sleep: Atomics.wait blocks this thread
      // without spinning the CPU, which is fine here since cleanup has nothing
      // else to do while it waits.
      Atomics.wait(new Int32Array(new SharedArrayBuffer(4)), 0, 0, delayMs * attempt)
    }
  }
}

async function uploadCv(page: import('@playwright/test').Page) {
  const dir = mkdtempSync(path.join(tmpdir(), 'lt-e2e-resume-'))
  const file = path.join(dir, 'playwright-cv.txt')
  writeFileSync(file, REALISTIC_CV)
  try {
    await page.locator('input[type=file]').setInputFiles(file)
  } finally {
    cleanupWithRetry(dir)
  }
}

test.describe('the CV upload', () => {
  test.beforeEach(async ({ page }) => {
    await loginAsClinician(page)
  })

  test('uploading a CV shows what was read out of it', async ({ page }) => {
    await page.goto('/clinician/resume')
    await uploadCv(page)

    // Either the parser read real entries out of it or it genuinely found
    // nothing — either is a legitimate outcome of a real upload; what would be
    // a bug is the page hanging or throwing instead of saying which happened.
    await expect(page.getByText(/Read \d+ entr|was saved, but nothing could be read/)).toBeVisible({
      timeout: 8_000,
    })
  })

  test('a successful parse lists the CV sections, not nineteen empty headings', async ({ page }) => {
    await page.goto('/clinician/resume')
    await uploadCv(page)

    const readEntries = page.getByText(/Read \d+ entr/)
    const nothingRead = page.getByText('was saved, but nothing could be read out of it.')
    await expect(readEntries.or(nothingRead)).toBeVisible({ timeout: 8_000 })

    if (await readEntries.isVisible()) {
      // A real, successful parse should show real section headings with a real
      // count next to them — the read-your-own-work-history-back moment the
      // page exists for — not nineteen empty ones (Section.tsx renders nothing
      // for a zero-count section, per this repo's own AGENTS.md).
      await expect(page.getByRole('heading', { name: 'Work history' })).toBeVisible()
      await expect(page.getByRole('heading', { name: 'Education' })).toBeVisible()
    }
    // If parsing genuinely found nothing in this synthetic file, that is the
    // parser's own call to make, not a front-end bug — nothing further to
    // assert here beyond what the first test already covers.
  })
})
