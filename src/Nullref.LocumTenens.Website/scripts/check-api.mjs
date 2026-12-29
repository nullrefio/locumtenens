// `npm run check:api` — fails when src/lib/api-schema.d.ts is not what openapi-typescript
// generates from the committed openapi.json, i.e. someone regenerated the contract without
// regenerating the client (or edited the generated file by hand). Fix with
// `npm run generate:api`.
//
// Plain Node rather than a shell one-liner so it runs the same on Windows and Linux.
// Line endings are normalised before comparing, because git may check the file out as CRLF.

import { spawnSync } from 'node:child_process'
import { mkdtempSync, readFileSync, rmSync } from 'node:fs'
import { tmpdir } from 'node:os'
import path from 'node:path'
import { fileURLToPath } from 'node:url'

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..')
const committed = path.join(root, 'src', 'lib', 'api-schema.d.ts')
const cli = path.join(root, 'node_modules', 'openapi-typescript', 'bin', 'cli.js')

const dir = mkdtempSync(path.join(tmpdir(), 'lt-api-schema-'))
const fresh = path.join(dir, 'api-schema.d.ts')

try {
  const run = spawnSync(process.execPath, [cli, path.join(root, 'openapi.json'), '-o', fresh], {
    cwd: root,
    stdio: ['ignore', 'ignore', 'inherit'],
  })
  if (run.status !== 0) {
    console.error('check:api: openapi-typescript failed')
    process.exit(run.status ?? 1)
  }

  const normalise = (file) => readFileSync(file, 'utf8').replace(/\r\n/g, '\n')
  let current
  try {
    current = normalise(committed)
  } catch {
    console.error('check:api: src/lib/api-schema.d.ts is missing. Run `npm run generate:api`.')
    process.exit(1)
  }

  if (current !== normalise(fresh)) {
    console.error(
      'check:api: src/lib/api-schema.d.ts is out of date with openapi.json. ' +
        'Run `npm run generate:api` and commit the result.',
    )
    process.exit(1)
  }
  console.log('check:api: src/lib/api-schema.d.ts matches openapi.json')
} finally {
  rmSync(dir, { recursive: true, force: true })
}
