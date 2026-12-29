import { defineConfig } from '@playwright/test';
import suite from './playwright.config';

/** The full sweep of the console's pages, on its own: `pnpm test:sweep`, in Chromium alone. */
export default defineConfig({
  ...suite,
  testIgnore: [],
  testMatch: '**/Sweep.browser.ts',
  projects: suite.projects?.filter(({ name }) => name === 'chromium'),
});
