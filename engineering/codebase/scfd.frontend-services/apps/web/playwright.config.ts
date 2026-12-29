import { defineConfig, devices } from '@playwright/test';

/** The console's browser suite: the built demo in Chromium and WebKit, under a mouse and under touch, with no window. */
const port = Number(process.env.BROWSER_SUITE_PORT ?? 8466);

/** What a run writes, a folder a port, so two suites at once share none; in node_modules, so none is committed. */
const output = `node_modules/.playwright/${port}`;
const demo = `${output}/demo`;

export default defineConfig({
  testDir: 'browser',
  testMatch: '**/*.browser.ts',
  // Every page in every language at every width takes minutes: `pnpm test:sweep` (`playwright.sweep.config.ts`).
  testIgnore: '**/Sweep.browser.ts',
  outputDir: `${output}/results`,
  // Each route runs as one test per size group, all at once.
  fullyParallel: true,
  // A key route holds three pages, and other suites share the machine: more workers made a run slower.
  workers: process.env.CI ? 2 : 4,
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
    { name: 'webkit', workers: 2, use: { ...devices['Desktop Safari'] } },
  ],
  webServer: {
    // The app reads the package's `dist/`, so its code is built first; its type files stay.
    command:
      `pnpm --filter @wod-sdk-beta/fe-scfd build:code && ` +
      `pnpm exec vite build --logLevel error --config vite.browser.config.ts --mode demo --outDir ${demo} && ` +
      `pnpm exec vite preview --mode demo --outDir ${demo} --port ${port} --strictPort`,
    url: `http://localhost:${port}/`,
    reuseExistingServer: false,
    timeout: 180_000,
  },
});
