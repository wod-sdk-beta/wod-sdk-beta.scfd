import { expect, type Browser, type Page } from '@playwright/test';
import { openTab, sizeOf, test, type Size } from './OpenTab';
import { settle } from './Settle';

/** What stays put on the source page while its content scrolls, and the space between the parts that stack. */

const SourcePath = '/sources/00000000-0000-4000-8000-000000000200';

/** Both are low, which leaves every tab something to scroll. */
const Devices = { desktop: [1440, 600], phone: sizeOf(375) } as const satisfies Record<string, Size>;

/** Opens a tab of the source page and waits until it holds still. */
async function open(browser: Browser, tab: string, size: Size) {
  const page = await openTab(browser, size);
  await page.goto(`${SourcePath}${tab}`);
  await page.locator('[data-source-region] > :not([data-view-loading])').first().waitFor();
  await page.evaluate(() => document.fonts.ready);
  await settle(page, false);
  return page;
}

/** The top and bottom of each part, read from one layout, and the fill of the parts that must cover what passes. */
function measure(page: Page) {
  return page.evaluate(() => {
    const read = (selector: string) => {
      const element = document.querySelector(selector);
      if (!element) return { top: Number.NaN, bottom: Number.NaN, above: 0, below: 0, isFilled: false, isOnTop: false };
      const { top, bottom, left, width } = element.getBoundingClientRect();
      const style = getComputedStyle(element);
      return {
        top: Math.round(top),
        bottom: Math.round(bottom),
        above: parseFloat(style.paddingTop),
        below: parseFloat(style.paddingBottom),
        isFilled: !['rgba(0, 0, 0, 0)', 'transparent'].includes(style.backgroundColor),
        isOnTop: element.contains(document.elementFromPoint(left + width / 2, (top + bottom) / 2)),
      };
    };
    const bar = document.querySelector('[data-source-filter-bar]');
    const after = bar?.nextElementSibling?.getBoundingClientRect().top;
    return {
      main: read('main'),
      header: read('header[aria-label="Source"]'),
      tabs: read('[data-source-tab-row]'),
      body: read('[data-locked-body]'),
      content: read('[data-source-region] > *'),
      bar: read('[data-source-filter-bar]'),
      after: after === undefined ? Number.NaN : Math.round(after),
    };
  });
}

/** Scrolls whichever box holds the open tab: its body on a desktop, the page's main on a phone. */
const scroll = (page: Page, by: number) =>
  page.evaluate((distance) => {
    const body = document.querySelector('[data-locked-body]')!;
    const box = body.hasAttribute('data-scroll-region') ? body : document.querySelector('main')!;
    box.scrollTop += distance;
    return box.scrollTop;
  }, by);

test('desktop: the header and the tabs stay while the tab scrolls, and the filter bar pins under them', async ({
  browser,
}) => {
  const page = await open(browser, '/posts', Devices.desktop);
  const atRest = await measure(page);
  expect(await scroll(page, 400)).toBe(400);
  const scrolled = await measure(page);
  expect([scrolled.header.top, scrolled.tabs.top]).toEqual([atRest.header.top, atRest.tabs.top]);
  expect(scrolled.bar.top).toBe(scrolled.body.top);
  expect([scrolled.bar.isFilled, scrolled.bar.isOnTop], 'rows pass under the bar').toEqual([true, true]);
  // At the end the tab's own 40px stands above the console's page end, and a scroll past it goes no further out.
  await scroll(page, 100_000);
  const end = await measure(page);
  expect(end.body.bottom - end.content.bottom, 'the page end').toBeGreaterThanOrEqual(40);
  const chain = await page.locator('[data-locked-body]').evaluate((body) => getComputedStyle(body).overscrollBehaviorY);
  expect(chain).toBe('contain');
});

test('phone: the header scrolls away, the tab row sticks with its fill and the filter bar under it', async ({
  browser,
}) => {
  for (const tab of ['/posts', '/processed']) {
    const page = await open(browser, tab, Devices.phone);
    expect(await scroll(page, 400), tab).toBeGreaterThan(200);
    const scrolled = await measure(page);
    expect(scrolled.header.bottom, 'the header has left').toBeLessThan(scrolled.main.top + 1);
    expect(scrolled.tabs.top, 'the tab row sticks').toBe(scrolled.main.top);
    expect([scrolled.tabs.isFilled, scrolled.tabs.isOnTop], 'content passes under the tabs').toEqual([true, true]);
    expect(scrolled.bar.top, 'the filter bar pins under the tabs').toBe(scrolled.tabs.bottom);
    expect([scrolled.bar.isFilled, scrolled.bar.isOnTop]).toEqual([true, true]);
    await page.context().close();
  }
});

for (const [device, size] of Object.entries(Devices))
  test(`${device}: 20px under the tabs, or a filter bar right at them with 12px above and below it`, async ({
    browser,
  }) => {
    for (const tab of ['', '/pipelines', '/settings']) {
      const page = await open(browser, tab, size);
      const { tabs, content } = await measure(page);
      expect(content.top - tabs.bottom, tab || 'overview').toBe(20);
      await page.context().close();
    }
    for (const tab of ['/posts', '/processed', '/runs']) {
      const page = await open(browser, tab, size);
      const { tabs, bar, after } = await measure(page);
      expect(bar.top, `${tab}: no band under the tabs`).toBe(tabs.bottom);
      expect([bar.above, after - (bar.bottom - bar.below)], tab).toEqual([12, 12]);
      await page.context().close();
    }
  });
