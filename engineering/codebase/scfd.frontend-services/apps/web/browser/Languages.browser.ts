import { expect, test, type Page } from '@playwright/test';

/** The console in Russian and Uzbek: a choice is kept over a reload, and the longer words still fit. */

const Sizes = { desktop: { width: 1440, height: 900 }, phone: { width: 390, height: 844 } } as const;

/** What a reader of each language sees on the two pages whose texts have moved. */
const Languages = [
  { code: 'ru', name: 'Русский', subscribers: 'Подписчики', access: 'Доступ', session: 'Текущий сеанс', more: 'Ещё' },
  {
    code: 'uz',
    name: "O'zbekcha",
    subscribers: 'Obunachilar',
    access: 'Kirish huquqi',
    session: 'Joriy seans',
    more: 'Yana',
  },
] as const;

/** Text that is cut without a mark that says so, and content wider than the page. */
function misfits() {
  const root = document.documentElement;
  const wide = root.scrollWidth > root.clientWidth ? [`page ${root.scrollWidth} > ${root.clientWidth}`] : [];
  const main = document.querySelector('main');
  if (main && main.scrollWidth > main.clientWidth) wide.push(`main ${main.scrollWidth} > ${main.clientWidth}`);
  const cut = [...document.querySelectorAll<HTMLElement>('button, a, h1, h2, h3, p, label > span')].filter(
    (element) =>
      element.offsetParent !== null &&
      !element.closest('.sr-only') &&
      element.scrollWidth > element.clientWidth + 1 &&
      getComputedStyle(element).overflowX === 'hidden' &&
      getComputedStyle(element).textOverflow !== 'ellipsis',
  );
  return [...wide, ...cut.map((element) => `${element.tagName} ${element.textContent?.trim()}`)];
}

async function chooseLanguage(page: Page, name: string) {
  await page.getByRole('button', { name: 'Account menu for Demo operator' }).click();
  await page.getByRole('menuitemradio', { name }).click();
}

for (const [size, viewport] of Object.entries(Sizes))
  for (const { code, name, subscribers, access, session, more } of Languages)
    test(`${name} stays after a reload and fits on a ${size}`, async ({ page }) => {
      await page.setViewportSize(viewport);
      await page.goto('/subscribers');
      await expect(page.getByRole('heading', { level: 1 })).toHaveText('Subscribers');
      await chooseLanguage(page, name);
      const title = page.getByRole('heading', { level: 1 });
      await expect(title).toHaveText(subscribers);
      await expect(page).toHaveTitle(`${subscribers} · SCFD`);
      await expect(page.locator('html')).toHaveAttribute('lang', code);

      await page.reload();
      await expect(title).toHaveText(subscribers);
      await expect(page.locator('html')).toHaveAttribute('lang', code);
      expect(await page.evaluate(misfits)).toEqual([]);

      await page.goto('/access');
      await expect(title).toHaveText(access);
      await expect(page.getByRole('heading', { level: 2, name: session })).toBeVisible();
      expect(await page.evaluate(misfits)).toEqual([]);

      if (size === 'phone') {
        await page.getByRole('button', { name: more, exact: true }).click();
        await expect(page.getByRole('dialog').getByRole('link', { name: subscribers })).toBeVisible();
        expect(await page.evaluate(misfits)).toEqual([]);
      }
    });

test('a new reader gets the language of their browser', async ({ browser }) => {
  const context = await browser.newContext({ locale: 'uz-UZ' });
  const page = await context.newPage();
  await page.goto('/access');
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('Kirish huquqi');
  await context.close();
});

test('a kept language whose texts are slow opens the page in English and shows once they are here', async ({
  page,
}) => {
  await page.addInitScript(() => localStorage.setItem('scfd.language', JSON.stringify('ru')));
  let arrive = () => {};
  const slow = new Promise<void>((resolve) => (arrive = resolve));
  await page.route(/RussianShell/, async (route) => {
    await slow;
    await route.continue();
  });
  // WebKit counts the held import into the page's load.
  await page.goto('/access', { waitUntil: 'commit' });
  const title = page.getByRole('heading', { level: 1 });
  // The page waits some seconds for the kept language before it opens in English.
  await expect(title).toHaveText('Access', { timeout: 20_000 });
  arrive();
  await expect(title).toHaveText('Доступ');
  await expect(page.locator('html')).toHaveAttribute('lang', 'ru');
});

test('a kept language whose texts do not load opens the page in English and says what to do', async ({ page }) => {
  await page.addInitScript(() => localStorage.setItem('scfd.language', JSON.stringify('uz')));
  await page.route(/UzbekShell/, (route) => route.abort());
  await page.goto('/access');
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('Access');
  // The notice stands once; a live region repeats its words for a screen reader.
  const notices = page.getByRole('region', { name: 'Notifications' });
  await expect(notices.getByText('The language could not be loaded. Reload the page and try again.')).toHaveCount(1);
});
