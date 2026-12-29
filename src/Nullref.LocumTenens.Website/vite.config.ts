/// <reference types="vitest/config" />
import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'

export default defineConfig({
  plugins: [react()],
  server: {
    port: 5684,
    proxy: {
      // The site talks to the API through a relative /api/v1 base URL, so the same
      // client code works behind nginx in production with no CORS negotiation.
      '/api': {
        target: process.env.VITE_API_TARGET ?? 'http://localhost:6244',
        changeOrigin: true,
      },
    },
  },
  test: {
    // Unit tests for the pure helpers in src/lib. Only *.test.ts(x) under src/ — the
    // Playwright suite in e2e/ uses *.spec.ts and is run by `npm run test:e2e`.
    include: ['src/**/*.test.{ts,tsx}'],
    environment: 'node',
  },
})
