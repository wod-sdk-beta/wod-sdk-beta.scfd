import { expect, test } from '@playwright/test';

/** The tabs of a source, each a chunk of its own: loaded ahead while the page is idle, and said when one did not load. */

const Source = '/sources/00000000-0000-4000-8000-000000000200';
const RunsCode = /ContentSourceRunsTab\.vue/;

test('a tab opens at once: its code came while the page was idle', async ({ page }) => {
  const code = page.waitForResponse(RunsCode);
  await page.goto(`${Source}/posts`);
  await expect(page.locator('[data-source-filter-bar]')).toBeVisible();
  await (await code).finished();
  await page.route(RunsCode, (route) => route.abort());
  await page.getByRole('tab', { name: 'Runs' }).click();
  await expect(page.locator('table[aria-label="Runs"]')).toBeVisible();
});

test('a tab whose code did not load says so, and Retry brings it', async ({ page }) => {
  await page.route(RunsCode, (route) => route.abort());
  await page.goto(`${Source}/runs`);
  const failure = page.getByRole('alert').filter({ hasText: 'This part of the page could not be loaded.' });
  await expect(failure).toBeVisible();
  // The rest of the page stands: another tab opens.
  await page.getByRole('tab', { name: 'Posts' }).click();
  await expect(page.locator('[data-source-filter-bar]')).toBeVisible();
  await page.getByRole('tab', { name: 'Runs' }).click();
  await expect(failure).toBeVisible();
  await page.unroute(RunsCode);
  await page.getByRole('button', { name: 'Retry: This part of the page' }).click();
  await expect(page.locator('table[aria-label="Runs"]')).toBeVisible();
});
