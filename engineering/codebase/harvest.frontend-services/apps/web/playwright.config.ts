import { defineConfig, devices } from '@playwright/test';

/**
 * The key-route browser suite: the demo client in Chromium and WebKit at the widths of `widths-automated.md`, under a
 * mouse and under touch. Run with `pnpm test:browser`; it serves the demo on its own port and stops it after. The
 * package build must exist first (`pnpm build:packages`), as for `dev:demo`.
 */
const port = Number(process.env.BROWSER_SUITE_PORT ?? 8466);

export default defineConfig({
  testDir: 'browser',
  testMatch: '**/*.browser.ts',
  // Kept inside node_modules so a run leaves nothing to commit.
  outputDir: 'node_modules/.playwright/results',
  // Each route runs as one test per size group, all at once (`widths-automated.md`: parallel batches). 16 is this
  // machine's core count (`sysctl -n hw.ncpu`); CI runners are smaller. `pnpm test:browser:route posts` runs one route
  // in Chromium while building.
  fullyParallel: true,
  workers: process.env.CI ? 2 : 16,
  forbidOnly: !!process.env.CI,
  retries: 0,
  timeout: 120_000,
  reporter: [['list']],
  use: { baseURL: `http://localhost:${port}` },
  projects: [
    { name: 'chromium', use: { ...devices['Desktop Chrome'] } },
    { name: 'webkit', use: { ...devices['Desktop Safari'] } },
  ],
  webServer: {
    command: `pnpm exec vite --mode demo --port ${port} --strictPort`,
    url: `http://localhost:${port}/`,
    reuseExistingServer: false,
    timeout: 60_000,
  },
});
