import { test as base, type Browser, type BrowserContextOptions } from '@playwright/test';

/** Opening a page, the one way for every suite, and closing it after its test. */

/** The day the demo is read on, so its ages and dates never change. */
export const Now = new Date('2026-11-27T09:00:00Z');

/** The width and the height of a page. */
export type Size = readonly [width: number, height: number];

export const Desktop: Size = [1440, 900];

/** An upright phone by its width: its screen, and the page Safari's bars leave of it. */
const PhonePages: Readonly<Record<number, { readonly page: number; readonly screen: number }>> = {
  320: { page: 454, screen: 568 },
  375: { page: 547, screen: 667 },
  402: { page: 714, screen: 874 },
  425: { page: 766, screen: 926 },
};

/** The page of a phone this wide, or a window of another width, 900px high. */
export const sizeOf = (width: number): Size => [width, PhonePages[width]?.page ?? 900];

/** The width of today's usual iPhone. */
export const PhoneWidth = 402;
export const Phone = sizeOf(PhoneWidth);

/** The suite's `test`: it closes every tab its test opened, also when the test failed. */
export const test = base.extend<{ closeTabs: void }>({
  closeTabs: [
    async ({ browser }, use) => {
      await use();
      await Promise.all(browser.contexts().map((context) => context.close()));
    },
    { auto: true },
  ],
});

/** What a tab has beside its size: Playwright's own options, and the suite's. */
export interface TabOptions extends BrowserContextOptions {
  /** What the browser remembers of the console, by its key. */
  readonly kept?: Readonly<Record<string, string>>;
  /** Scripts that run in every page before its own. */
  readonly scripts?: readonly string[];
  /** Whether time passes: Vue drops a press that is no later than a handler it added, so some presses need it. */
  readonly isLive?: boolean;
}

/** Opens an empty tab of this size: the clock on the demo's day, little motion, and touch below a desktop. */
export async function openTab(browser: Browser, [width, height]: Size, options: TabOptions = {}) {
  const { kept = {}, scripts = [], isLive = false, hasTouch = width < 1024, ...more } = options;
  const context = await browser.newContext({
    viewport: { width, height },
    ...(hasTouch && { screen: { width, height: PhonePages[width]?.screen ?? height } }),
    hasTouch,
    isMobile: hasTouch,
    reducedMotion: 'reduce',
    ...more,
  });
  if (!isLive) await context.clock.setFixedTime(Now);
  for (const content of scripts) await context.addInitScript({ content });
  await context.addInitScript((entries) => {
    for (const [key, value] of Object.entries(entries)) localStorage.setItem(key, JSON.stringify(value));
  }, kept);
  return context.newPage();
}
