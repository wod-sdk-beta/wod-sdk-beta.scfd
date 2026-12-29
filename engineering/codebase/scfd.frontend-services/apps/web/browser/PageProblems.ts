import type { Browser, Page } from '@playwright/test';
import { openTab, type Size } from './OpenTab';
import {
  auditReach,
  brokenWords,
  coveredTexts,
  crossedTexts,
  cutBoxes,
  edgesOf,
  lostControls,
  neutralScrollbarsScript,
  spilledTexts,
  wideBoxes,
} from './Probe';
import { reachAllowanceFor } from './TouchDeclarations';

/** Opening a console page at one width and finding what is wrong with it, shared by the page suite and the sweep. */

/** Opens an empty tab of this size that draws no scrollbar and records what a page logs as an error. */
export async function openWatchedTab(
  browser: Browser,
  size: Size,
  errors: string[],
  kept: Readonly<Record<string, string>>,
): Promise<Page> {
  const [width] = size;
  const page = await openTab(browser, size, { deviceScaleFactor: 1, kept, scripts: [neutralScrollbarsScript()] });
  page.on('console', (message) => {
    if (message.type() === 'error') errors.push(`@${width} console: ${message.text().slice(0, 200)}`);
  });
  page.on('pageerror', (error) => errors.push(`@${width} error: ${error.message.slice(0, 200)}`));
  return page;
}

/** What is wrong with the page as it stands: it runs sideways, or cuts, crosses, crowds or misnames something. */
export async function problemsOf(page: Page) {
  const problems: string[] = [];
  const { extents, escapes, wide } = await page.evaluate(edgesOf);
  if (extents.scrollWidth > extents.clientWidth)
    problems.push(`page scrolls sideways (${extents.scrollWidth} > ${extents.clientWidth})`);
  if (extents.mainScroll > extents.mainClient)
    problems.push(`main scrolls sideways (${extents.mainScroll} > ${extents.mainClient}) ← ${wide.join(' / ')}`);
  for (const escape of escapes) problems.push(`${escape} leaves the viewport sideways`);
  for (const lost of await page.evaluate(lostControls)) problems.push(`out of reach: ${lost}`);
  for (const box of await page.evaluate(cutBoxes)) problems.push(`cut: ${box}`);
  for (const text of await page.evaluate(spilledTexts)) problems.push(`spills: ${text}`);
  for (const box of await page.evaluate(wideBoxes)) problems.push(`wider than its column: ${box}`);
  for (const word of await page.evaluate(brokenWords)) problems.push(`broken word: ${word}`);
  for (const text of await page.evaluate(coveredTexts)) problems.push(`covered: ${text}`);
  for (const pair of await page.evaluate(crossedTexts)) problems.push(`text over text: ${pair}`);
  for (const role of ['button', 'link', 'combobox', 'searchbox', 'textbox', 'tab', 'checkbox', 'switch'] as const)
    for (const unnamed of await page.getByRole(role, { name: /^$/ }).all())
      problems.push(`${role} without a name: ${await unnamed.evaluate((element) => element.outerHTML.slice(0, 160))}`);
  // What lies under an open layer is not the reader's to press.
  const layers = '[role=dialog], [role=alertdialog], [role=menu], [role=listbox]';
  const scope = (await page.locator(layers).count()) ? layers : undefined;
  const isTouch = await page.evaluate(() => matchMedia('(pointer: coarse)').matches);
  for (const miss of await page.evaluate(auditReach, scope)) {
    const { tag, label, box, cls, own, none, thieves, coreThieves } = miss;
    // Another control takes part of the 24px square at a control's centre: the two overlap or crowd each other.
    if (coreThieves.length)
      problems.push(`overlap: ${tag} "${label}" ${box} ← ${coreThieves.join(' / ')} · ${cls.slice(0, 120)}`);
    else if (isTouch && !reachAllowanceFor(miss))
      problems.push(
        `reach: ${tag} "${label}" ${box} own ${own}% none ${none}% ← ${thieves.join(' / ')} · ${cls.slice(0, 120)}`,
      );
  }
  return problems;
}
