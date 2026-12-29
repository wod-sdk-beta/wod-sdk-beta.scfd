import { expect, type Page } from '@playwright/test';
import { Desktop, openTab, Phone, test } from './OpenTab';

/** The Subjects list past its first page, on the demo's 244 subjects: the gate, the scroll, the end and the way back. */

const shownNames = (page: Page) =>
  page.getByRole('list', { name: 'Subjects' }).getByRole('listitem').getByRole('link').allTextContents();

for (const [device, size] of [
  ['a desktop', Desktop],
  ['a phone', Phone],
] as const) {
  test(`subjects: Show more and then the scroll bring every subject on ${device}`, async ({ browser, browserName }) => {
    const page = await openTab(browser, size, { isLive: true });
    await page.goto('/subjects');
    const count = page.locator('[data-subjects-count]');
    const more = page.getByRole('button', { name: 'Show more' });
    await expect(count).toHaveText('100 subjects loaded, more below');
    const [first] = await shownNames(page);

    await more.click();
    // Focus moves to the first subject the press brought, so the keyboard reads on from there.
    await expect(page.locator('[data-load-more-index="100"] a')).toBeFocused();

    // From here the list loads by itself as the reader nears its end; its box is as tall as every loaded row.
    const list = page.getByRole('list', { name: 'Subjects' });
    await expect
      .poll(async () => {
        await list.evaluate((element) => element.scrollIntoView({ block: 'end' }));
        return (await count.textContent())!.trim();
      })
      .toBe('244 subjects');
    await expect(more).toHaveCount(0);
    await expect(page.locator('[data-load-more-index="243"]')).toBeVisible();
    if (size === Desktop && browserName === 'chromium')
      await page.screenshot({ path: test.info().outputPath('end.png') });

    // The calendar and back keeps what is loaded.
    await page.getByRole('button', { name: 'Calendar' }).click();
    await expect(page.locator('section[aria-label] li a').first()).toBeVisible();
    await page.getByRole('button', { name: 'List', exact: true }).click();
    await expect(count).toHaveText('244 subjects');
    await expect(page.locator('[data-load-more-index="0"] a')).toHaveText(first!);

    // A name answers its best matches alone, and says so.
    await page.getByRole('searchbox', { name: 'Search subjects' }).fill('flat');
    await expect(count).toHaveText('100 subjects · First 100 only. Narrow the search to see the rest.');
    await expect(more).toHaveCount(0);
  });
}
