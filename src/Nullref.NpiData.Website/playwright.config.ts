import { defineConfig } from '@playwright/test'

// Runs against a local RestApi seeded with `import --limit 50000` (see e2e/README.md).
export default defineConfig({
  testDir: 'e2e/tests',
  // Screenshots of the visuals spec live in test-results/visuals; keep Playwright's own per-test output apart so it never clears them.
  outputDir: 'test-results/pw',
  use: {
    baseURL: process.env.E2E_BASE_URL ?? 'http://localhost:5173',
    launchOptions: { args: ['--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] },
  },
  webServer: process.env.E2E_BASE_URL
    ? undefined
    : { command: 'npm run dev', url: 'http://localhost:5173', reuseExistingServer: true },
})
