import { expect, test, type Page } from '@playwright/test';
import { load, settle } from './Settle';

/** A switch of the language on an open page: the page reads again and ends as one opened in that language. */

const Desktop = [1440, 900] as const;
const Now = new Date('2026-11-27T09:00:00Z');
const idOf = (ordinal: number) => `00000000-0000-4000-8000-${String(ordinal).padStart(12, '0')}`;
const Source = `/sources/${idOf(200)}`;

/** Each page that reads for itself, with a word of the server's where the page shows one unopened. */
const Pages: Readonly<Record<string, { path: string; ru?: string; uz?: string }>> = {
  'source overview': { path: Source },
  posts: { path: `${Source}/posts` },
  processed: { path: `${Source}/processed` },
  runs: { path: `${Source}/runs`, ru: 'Выставки', uz: "Ko'rgazmalar" },
  'processed post with its passes': { path: `${Source}/processed/first`, ru: 'Стиль и мода', uz: 'Uslub va moda' },
  subjects: { path: '/subjects', ru: 'Женская мода', uz: 'Ayollar modasi' },
  subject: { path: '/subjects/first', ru: 'Женская мода', uz: 'Ayollar modasi' },
  'run audit': {
    path: `/pipelines/${idOf(9)}/logs`,
    ru: 'Время прямого запроса истекло',
    uz: "To'g'ridan-to'g'ri so'rov vaqti tugadi",
  },
  stages: { path: `/pipelines/${idOf(5)}/overview`, ru: 'Мода', uz: 'Moda' },
  discoveries: { path: `/pipelines/${idOf(7)}/discoveries`, ru: 'Концерты', uz: 'Konsertlar' },
};

/** Opens a page; one that ends in `/first` is opened through the first item of its list. */
async function open(page: Page, path: string) {
  const list = path.replace(/\/first$/, '');
  await load(page, list, Desktop);
  if (list !== path) {
    const item = page.locator(`main a[href*="${list}/"]`).first();
    await item.waitFor();
    await load(page, (await item.getAttribute('href'))!, Desktop);
  }
  await settle(page, false);
}

/** Every text the page shows or names to a screen reader, in order. */
const textsOf = (page: Page) =>
  page.evaluate(() => {
    const main = document.querySelector('main')!;
    const spoken = [...main.querySelectorAll('[aria-label], [title], [placeholder], img[alt]')].flatMap((element) =>
      ['aria-label', 'title', 'placeholder', 'alt'].flatMap((name) => element.getAttribute(name) ?? []),
    );
    return [...main.innerText.split('\n'), ...spoken].map((text) => text.trim()).filter(Boolean);
  });

async function chooseLanguage(page: Page, name: string) {
  await page.getByRole('button', { name: 'Account menu for Demo operator' }).click();
  await page.getByRole('menuitemradio', { name }).click();
}

test.beforeEach(async ({ context }) => {
  await context.clock.setFixedTime(Now);
});

for (const { code, name } of [
  { code: 'ru', name: 'Русский' },
  { code: 'uz', name: "O'zbekcha" },
] as const)
  for (const [title, place] of Object.entries(Pages))
    test(`${title}: no text of the old language is left after a switch to ${name}`, async ({ browser, page }) => {
      const context = await browser.newContext({ locale: 'en-US' });
      await context.clock.setFixedTime(Now);
      await context.addInitScript((kept) => localStorage.setItem('scfd.language', JSON.stringify(kept)), code);
      const opened = await context.newPage();
      await open(opened, place.path);
      const expected = await textsOf(opened);
      await context.close();
      expect(expected.join('\n')).toContain(place[code] ?? '');

      await open(page, place.path);
      expect(await textsOf(page)).not.toEqual(expected);
      await chooseLanguage(page, name);
      await expect(page.locator('html')).toHaveAttribute('lang', code);
      await expect.poll(async () => (await textsOf(page)).filter((text) => !expected.includes(text))).toEqual([]);
    });

test('a switch keeps the search, the filter and the place on the posts page', async ({ page }) => {
  await load(page, `${Source}/posts?language=en`, [1440, 500]);
  const search = page.getByRole('searchbox');
  await search.fill('a');
  await expect(page).toHaveURL(/[?&]q=a/);
  await expect(page.getByRole('group', { name: 'Results' })).toContainText('12 of 15');
  await settle(page, false);
  // The field is marked, so a page built anew would show.
  await search.evaluate((field) => (field.dataset.kept = 'yes'));
  const address = page.url();
  const list = page.locator('main div.overflow-y-auto').first();
  const scrolled = () => list.evaluate((element) => element.scrollTop);
  // The search's own answer may still land and take the list to its top.
  await expect(async () => {
    await list.evaluate((element) => (element.scrollTop = 300));
    await page.waitForTimeout(500);
    expect(await scrolled()).toBe(300);
  }).toPass();
  await chooseLanguage(page, 'Русский');
  await expect(page.locator('html')).toHaveAttribute('lang', 'ru');
  await expect(page.getByRole('button', { name: 'Фильтры (1)' })).toBeVisible();
  await settle(page, false);
  await expect(search).toHaveValue('a');
  await expect(search).toHaveAttribute('data-kept', 'yes');
  expect(page.url()).toBe(address);
  expect(await scrolled()).toBe(300);

  // The filter's own values come from the server.
  await page.getByRole('button', { name: 'Фильтры (1)' }).click();
  await expect(page.getByRole('group', { name: 'Раздел' })).toContainText('Мода');
});
