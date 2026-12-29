import { defineConfig, devices } from '@playwright/test';

/** The key-route browser suite: the demo client in Chromium and WebKit under a mouse and under touch. */
const port = Number(process.env.BROWSER_SUITE_PORT ?? 8466);

export default defineConfig({
  testDir: 'browser',
  testMatch: '**/*.browser.ts',
  // Kept inside node_modules so a run leaves nothing to commit.
  outputDir: 'node_modules/.playwright/results',
  // Each route runs as one test per size group, all at once; 16 workers is this machine's core count.
  fullyParallel: true,
  workers: process.env.CI ? 2 : 16,
  forbidOnly: !!process.env.CI,
  retries: 0,
  timeout: 120_000,
  reporter: [['list']],
  // The app opens in the browser's language, and the suite reads English.
  use: { baseURL: `http://localhost:${port}`, locale: 'en-US' },
  projects: [
    {
      name: 'chromium',
      // A test browser takes no media keys. Chrome keeps the last such list, so this one replaces Playwright's.
      use: {
        ...devices['Desktop Chrome'],
        launchOptions: { args: ['--disable-features=MediaSessionService'] },
      },
    },
    { name: 'webkit', use: { ...devices['Desktop Safari'] } },
  ],
  webServer: {
    command: `pnpm exec vite --mode demo --port ${port} --strictPort`,
    url: `http://localhost:${port}/`,
    reuseExistingServer: false,
    timeout: 60_000,
  },
});
