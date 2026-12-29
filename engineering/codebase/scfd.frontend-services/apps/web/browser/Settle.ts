import type { Page } from '@playwright/test';
import { layoutSignature } from './Probe';

/** Loading a route and waiting for its layout, shared by the suites that measure whole pages. */

/** Sets the size and loads the route afresh, as a person opening the page on that device would. */
export async function load(page: Page, path: string, [width, height]: readonly [number, number]) {
  await page.setViewportSize({ width, height });
  await page.goto(path);
  await page.waitForFunction(() => document.querySelectorAll('#root *').length > 50);
  await page.evaluate(() => document.fonts.ready);
}

/** Waits until the layout holds still: two equal signatures 120ms apart, with no image, view or animation under way. */
export async function settle(page: Page, rules: boolean) {
  let last = '';
  for (let attempt = 0; attempt < 30; attempt++) {
    if (rules) await page.evaluate(() => (window as unknown as { __applyInputRules(): void }).__applyInputRules());
    // A floating layer is placed again in the frame after a change, and a busy machine draws one late.
    await page.evaluate(() => new Promise((drawn) => requestAnimationFrame(() => requestAnimationFrame(drawn))));
    const next = await page.evaluate(layoutSignature);
    if (next === last && next.endsWith(':0')) return;
    last = next;
    await page.waitForTimeout(120);
  }
  throw new Error(`The layout of ${page.url()} never settled; its last signature was ${last}.`);
}
