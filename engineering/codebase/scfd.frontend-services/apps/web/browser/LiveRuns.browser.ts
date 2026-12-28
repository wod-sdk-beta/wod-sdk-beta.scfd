import { expect, test, type Page } from '@playwright/test';

/** The Runs tab over the demo's run feed: a run moves on screen by itself, and a quiet console asks nothing. */

const RunsPath = '/sources/00000000-0000-4000-8000-000000000200/runs';

/** Longer than two turns of the 5-second poll a console without a feed makes (milliseconds). */
const QuietMs = 12_000;

/** Counts the demo's answers, which it builds inside the page with `Response.json`. */
function countAnswers() {
  const page = window as unknown as { demoAnswers: number };
  const json = Response.json.bind(Response);
  page.demoAnswers = 0;
  Response.json = (data, init) => {
    page.demoAnswers++;
    return json(data, init);
  };
}

const answersOf = (page: Page) => page.evaluate(() => (window as unknown as { demoAnswers: number }).demoAnswers);

test('live runs: a started run shows each step, and nothing is asked while none changes', async ({ page }) => {
  await page.addInitScript(countAnswers);
  await page.goto(RunsPath);
  const newest = page.locator('table[aria-label="Runs"] [data-run-status]').first();
  await expect(newest).toBeVisible();
  // The first reads and the one that follows the feed's connection end well within this.
  await page.waitForTimeout(5000);
  const before = await answersOf(page);
  await page.waitForTimeout(QuietMs);
  expect(before).toBeGreaterThan(0);
  expect(await answersOf(page)).toBe(before);

  const statuses: string[] = [];
  await page.exposeFunction('seeStatus', (status: string) => {
    if (statuses.at(-1) !== status) statuses.push(status);
  });
  await newest.evaluate((row) => {
    const table = row.closest('table')!;
    const see = () => {
      const status = table.querySelector('[data-run-status]')?.getAttribute('data-run-status');
      if (status) void (window as unknown as { seeStatus(status: string): void }).seeStatus(status);
    };
    new MutationObserver(see).observe(table, { subtree: true, childList: true, attributes: true });
  });
  await page.getByRole('button', { name: 'Collect now' }).click();
  await expect.poll(() => statuses.slice(-3), { timeout: 15_000 }).toEqual(['queued', 'running', 'completed']);

  await page.waitForTimeout(5000);
  const after = await answersOf(page);
  await page.waitForTimeout(QuietMs);
  expect(await answersOf(page)).toBe(after);
});
