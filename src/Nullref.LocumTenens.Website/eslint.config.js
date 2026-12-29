import js from '@eslint/js'
import eslintConfigPrettier from 'eslint-config-prettier/flat'
import reactHooks from 'eslint-plugin-react-hooks'
import { reactRefresh } from 'eslint-plugin-react-refresh'
import { defineConfig, globalIgnores } from 'eslint/config'
import globals from 'globals'
import tseslint from 'typescript-eslint'

// ESLint 9 flat config: the standard Vite + React + TypeScript setup, with
// eslint-config-prettier last so formatting is left entirely to Prettier.
export default defineConfig([
  globalIgnores([
    'dist',
    'node_modules',
    'playwright-report',
    'test-results',
    'playwright/.cache',
    'e2e/.cache',
    'e2e/scripts/.state',
    // Bundled output of `npm run smoke` (esbuild writes it next to routes.mjs).
    'smoke/smoke.mjs',
    // Generated from openapi.json by `npm run generate:api`; never edited by hand.
    'src/lib/api-schema.d.ts',
  ]),
  {
    files: ['src/**/*.{ts,tsx}'],
    extends: [
      js.configs.recommended,
      tseslint.configs.recommended,
      reactHooks.configs.flat.recommended,
      reactRefresh.configs.vite(),
    ],
    languageOptions: {
      ecmaVersion: 2022,
      globals: globals.browser,
    },
    rules: {
      // Downgraded from the plugins' recommended `error` to `warn`: each flags a deliberate,
      // pre-existing pattern that needs a structural change rather than a lint fix.
      //
      // Every page loads its data with fetch-then-setState inside useEffect. Moving that
      // to TanStack Query hooks (standard section 26) is the real fix and is its own piece of work.
      'react-hooks/set-state-in-effect': 'warn',
      // Context modules (auth, theme, lookups, jobActions) and StatusPills export their
      // hooks and helpers beside the provider/component on purpose.
      'react-refresh/only-export-components': 'warn',
      // Date.now() in render for "days left" countdowns; harmless at page granularity.
      'react-hooks/purity': 'warn',
    },
  },
  {
    // Node-side code: the Playwright suite and its config, the smoke and build scripts, tool configs.
    files: ['e2e/**/*.{ts,mjs,js}', 'smoke/**/*.mjs', 'scripts/**/*.mjs', '*.{ts,js,mjs}'],
    extends: [js.configs.recommended, tseslint.configs.recommended],
    languageOptions: {
      ecmaVersion: 2022,
      globals: globals.node,
    },
  },
  eslintConfigPrettier,
])
