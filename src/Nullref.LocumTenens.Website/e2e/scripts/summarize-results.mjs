#!/usr/bin/env node
// Turns Playwright's JSON reporter output into a short markdown failure list — meant to be read
// by whoever (or whatever) is driving the fix-and-retry loop without opening the HTML report on
// every iteration. Usage: summarize-results.mjs <results.json> <out.md>
import { readFileSync, writeFileSync, existsSync } from 'node:fs'

const [, , inPath, outPath] = process.argv
if (!inPath || !outPath) {
  console.error('usage: summarize-results.mjs <results.json> <out.md>')
  process.exit(2)
}

if (!existsSync(inPath)) {
  writeFileSync(outPath, `# e2e results\n\nNo results file at ${inPath} — the run likely crashed before Playwright wrote a report. Check the console output above.\n`)
  process.exit(0)
}

const data = JSON.parse(readFileSync(inPath, 'utf8'))
const failures = []
let passed = 0, skipped = 0

function walk(suite, fileHint) {
  const file = suite.file ?? fileHint
  for (const spec of suite.specs ?? []) {
    for (const test of spec.tests ?? []) {
      const last = test.results?.[test.results.length - 1]
      const status = last?.status ?? 'unknown'
      if (status === 'passed') { passed++; continue }
      if (status === 'skipped') { skipped++; continue }
      const attachments = (last?.attachments ?? [])
        .filter(a => a.path)
        .map(a => `${a.name}: ${a.path}`)
      failures.push({
        title: [...(suite.title ? [suite.title] : []), spec.title].join(' > '),
        file: spec.file ?? file,
        line: spec.line,
        status,
        retries: (test.results?.length ?? 1) - 1,
        error: (last?.error?.message ?? last?.errors?.[0]?.message ?? '(no error message captured)').split('\n').slice(0, 6).join('\n'),
        attachments,
      })
    }
  }
  for (const child of suite.suites ?? []) walk(child, file)
}

for (const top of data.suites ?? []) walk(top)

const lines = []
lines.push('# e2e results')
lines.push('')
lines.push(`${passed} passed, ${failures.length} failed, ${skipped} skipped`)
lines.push('')

if (failures.length === 0) {
  lines.push('All green.')
} else {
  for (const f of failures) {
    lines.push(`## ${f.title}`)
    lines.push('')
    lines.push(`- file: \`${f.file}${f.line ? ':' + f.line : ''}\``)
    lines.push(`- status: ${f.status}${f.retries ? ` (after ${f.retries} retr${f.retries === 1 ? 'y' : 'ies'})` : ''}`)
    if (f.attachments.length) {
      for (const a of f.attachments) lines.push(`- ${a}`)
    }
    lines.push('')
    lines.push('```')
    lines.push(f.error)
    lines.push('```')
    lines.push('')
  }
}

writeFileSync(outPath, lines.join('\n'))
console.log(`${passed} passed, ${failures.length} failed, ${skipped} skipped -> ${outPath}`)
