import { defineConfig } from '@playwright/test'

// Runs against a local RestApi seeded with `import --limit 50000` (see e2e/README.md).
export default defineConfig({
  testDir: 'e2e/tests',
  use: { baseURL: process.env.E2E_BASE_URL ?? 'http://localhost:5173' },
  webServer: process.env.E2E_BASE_URL
    ? undefined
    : { command: 'npm run dev', url: 'http://localhost:5173', reuseExistingServer: true },
})
