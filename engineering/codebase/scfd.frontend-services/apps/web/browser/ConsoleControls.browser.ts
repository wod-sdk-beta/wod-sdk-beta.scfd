import { expect, test, type Browser, type Page } from '@playwright/test';

/** The console's controls: carousel, picker and calendar by mouse, keys and finger; search; the names of controls. */

const sourcePath = (id: string) => `/sources/00000000-0000-4000-8000-000000000${id}`;
const Now = new Date('2026-11-27T09:00:00Z');

async function open(browser: Browser, path: string, isTouch = false): Promise<Page> {
  const context = await browser.newContext({
    viewport: isTouch ? { width: 390, height: 844 } : { width: 1440, height: 900 },
    hasTouch: isTouch,
    isMobile: isTouch,
    reducedMotion: 'reduce',
  });
  await context.clock.setFixedTime(Now);
  const page = await context.newPage();
  await page.goto(path);
  return page;
}

/** The first post card with more than one photo, with the words its shown dot and arrows are read by. */
function photoCard(page: Page) {
  const card = page.locator('[data-post-card]').filter({ has: page.getByRole('button', { name: 'Next slide' }) });
  const first = card.first();
  return {
    card: first,
    next: first.getByRole('button', { name: 'Next slide' }),
    previous: first.getByRole('button', { name: 'Previous slide' }),
    /** The position of the photo that fills the card. */
    shown: () =>
      first.evaluate((element) => {
        const middle = element.getBoundingClientRect().left + element.clientWidth / 2;
        return [...element.querySelectorAll('[data-post-image]')].findIndex((image) => {
          const box = image.getBoundingClientRect();
          return box.left <= middle && middle < box.right;
        });
      }),
  };
}

test('card carousel: a mouse sees the arrows on hover, and a press turns the photo without opening the post', async ({
  browser,
}) => {
  const page = await open(browser, `${sourcePath('200')}/posts`);
  const { card, next, previous, shown } = photoCard(page);
  await card.scrollIntoViewIfNeeded();
  await page.mouse.move(0, 0);
  await expect(next).toHaveCSS('opacity', '0');
  // The text panel lies over the photo, so hovering it must show the arrows too.
  const box = (await card.boundingBox())!;
  await page.mouse.move(box.x + box.width / 2, box.y + box.height - 40);
  await expect(next).toHaveCSS('opacity', '1');
  await next.click();
  await expect.poll(shown).toBe(1);
  await previous.click();
  await expect.poll(shown).toBe(0);
  expect(new URL(page.url()).pathname).toBe(`${sourcePath('200')}/posts`);
  await page.context().close();
});

test('card carousel: keys reach the arrows, which show while focused', async ({ browser }) => {
  const page = await open(browser, `${sourcePath('200')}/posts`);
  const { next, shown } = photoCard(page);
  await next.focus();
  await expect(next).toHaveCSS('opacity', '1');
  await page.keyboard.press('Enter');
  await expect.poll(shown).toBe(1);
  await expect(next).toBeFocused();
  await page.context().close();
});

test('card carousel: a finger finds the arrows at rest', async ({ browser }) => {
  const page = await open(browser, `${sourcePath('200')}/posts`, true);
  const { card, next, shown } = photoCard(page);
  await card.scrollIntoViewIfNeeded();
  await expect(next).toHaveCSS('opacity', '1');
  await next.tap();
  await expect.poll(shown).toBe(1);
  expect(new URL(page.url()).pathname).toBe(`${sourcePath('200')}/posts`);
  await page.context().close();
});

test('choice picker: a mouse, keys and a finger choose an option, and Escape keeps the old one', async ({
  browser,
}) => {
  const page = await open(browser, '/subjects');
  const field = page.getByRole('combobox', { name: 'Subject type' });
  const before = (await field.textContent())!.trim();
  await field.click();
  const options = page.getByRole('option');
  const names = (await options.allTextContents()).map((name) => name.trim());
  expect(names.length).toBeGreaterThan(1);
  await options.nth(1).click();
  await expect(field).toHaveText(names[1]!);

  await field.focus();
  await page.keyboard.press('Enter');
  await expect(options.first()).toBeVisible();
  await page.keyboard.press('Escape');
  await expect(options).toHaveCount(0);
  await expect(field).toHaveText(names[1]!);
  await expect(field).toBeFocused();
  await page.keyboard.press('Enter');
  await expect(options.first()).toBeVisible();
  await page.keyboard.press('Home');
  await page.keyboard.press('Enter');
  await expect(field).toHaveText(names[0]!);
  expect(before).toBe(names[0]);
  await page.context().close();

  const phone = await open(browser, '/subjects', true);
  const touched = phone.getByRole('combobox', { name: 'Subject type' });
  await touched.tap();
  await phone.getByRole('option').nth(1).tap();
  await expect(touched).toHaveText(names[1]!);
  await phone.context().close();
});

const day = (page: Page, date: string) => page.locator(`[data-date="${date}"]`);

test('activity calendar: a hover shows a day’s card, and a click opens the day', async ({ browser }) => {
  const page = await open(browser, sourcePath('210'));
  const card = page.locator('[data-calendar-card]');
  await day(page, '2026-11-10').hover();
  await expect(card).toHaveAttribute('data-calendar-card', 'pointer');
  await expect(card).toContainText('10 Nov');
  await day(page, '2026-11-09').hover();
  await expect(card).toContainText('9 Nov');
  await page.mouse.move(0, 0);
  await expect(card).toHaveCount(0);
  await day(page, '2026-11-10').click();
  await expect(page).toHaveURL(/\/runs\?.*2026-11-10/);
  await page.context().close();
});

test('activity calendar: arrow keys move one tab stop, and Escape hides the card without moving it', async ({
  browser,
}) => {
  const page = await open(browser, sourcePath('210'));
  const card = page.locator('[data-calendar-card]');
  const stops = page.locator('[data-date][tabindex="0"]');
  await expect(stops).toHaveCount(1);
  await stops.focus();
  await page.keyboard.press('ArrowLeft');
  await expect(day(page, '2026-11-20')).toBeFocused();
  await expect(card).toContainText('20 Nov');
  await page.keyboard.press('ArrowUp');
  await expect(day(page, '2026-11-19')).toBeFocused();
  await expect(stops).toHaveCount(1);
  await page.keyboard.press('Escape');
  await expect(card).toHaveCount(0);
  await expect(day(page, '2026-11-19')).toBeFocused();
  await page.context().close();
});

test('activity calendar: a tap holds the card open, its button opens the day, and a tap outside hides it', async ({
  browser,
}) => {
  const page = await open(browser, sourcePath('210'), true);
  const card = page.locator('[data-calendar-card]');
  await day(page, '2026-11-10').tap();
  await expect(card).toHaveAttribute('data-calendar-card', 'touch');
  await expect(page).toHaveURL(new RegExp(`${sourcePath('210')}$`));
  await page.getByRole('heading', { level: 1 }).tap();
  await expect(card).toHaveCount(0);
  await day(page, '2026-11-10').tap();
  await card.getByRole('button').tap();
  await expect(page).toHaveURL(/\/runs\?.*2026-11-10/);
  await page.context().close();
});

test('search: typing narrows the posts, and the clear button by keys brings them back and keeps the focus', async ({
  browser,
}) => {
  const page = await open(browser, `${sourcePath('200')}/posts`);
  const cards = page.locator('[data-post-card]');
  await expect(cards.first()).toBeVisible();
  const total = await cards.count();
  const search = page.getByRole('searchbox', { name: 'Search posts' });
  await search.fill('fashion');
  await expect.poll(() => cards.count()).toBeLessThan(total);
  await page.getByRole('button', { name: 'Clear search' }).focus();
  await page.keyboard.press('Enter');
  await expect(search).toHaveValue('');
  await expect(search).toBeFocused();
  await expect(cards).toHaveCount(total);
  await page.context().close();
});

for (const path of ['/sources', `${sourcePath('200')}/posts`, `${sourcePath('200')}/settings`, '/subscribers'])
  test(`names: every button, link, picker and search box of ${path} has one`, async ({ browser }) => {
    const page = await open(browser, path);
    await expect(page.locator('main').getByRole('button').first()).toBeVisible();
    for (const role of ['button', 'link', 'combobox', 'searchbox', 'textbox', 'tab'] as const)
      await expect(page.getByRole(role, { name: /^$/ })).toHaveCount(0);
    await page.context().close();
  });
