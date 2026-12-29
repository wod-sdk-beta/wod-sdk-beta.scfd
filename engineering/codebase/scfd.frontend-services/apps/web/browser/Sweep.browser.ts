import { appendFileSync } from 'node:fs';
import { expect, type Browser, type Page } from '@playwright/test';
import { ConsolePages, idOf } from './ConsolePages';
import { faintInks } from './Contrast';
import { Desktop, Now, sizeOf, test, type Size } from './OpenTab';
import { openWatchedTab, problemsOf } from './PageProblems';
import { load, settle } from './Settle';

/** Every page and its open layers in each language at each width, and in both themes; `pnpm test:sweep`, not a pull request. */

/** The widths of the console by device class; a class is loaded once and then resized. */
const Devices = {
  phone: [sizeOf(320), sizeOf(375), sizeOf(425), [767, 1024]],
  tablet: [
    [768, 1024],
    [1023, 800],
  ],
  desktop: [[1024, 768], Desktop],
} as const satisfies Record<string, readonly Size[]>;
type Device = keyof typeof Devices;

const Languages = ['en', 'ru', 'uz'] as const;

/** The widths whose contrast is measured, in both themes and in one language: a colour does not follow the words. */
const ContrastWidths: readonly number[] = [375, 1440];

/** What a place is: its path, what the browser remembers, how its layer opens and where that layer exists. */
interface Place {
  readonly path: string;
  readonly kept?: Readonly<Record<string, string>>;
  readonly open?: (page: Page) => Promise<unknown>;
  readonly devices?: readonly Device[];
}

const Rows = { 'scfd.gallery-view': 'rows' };
const { source: Source, pipeline: Pipeline, stage: Stage } = ConsolePages;

/** Presses the first match and waits for the layer it opens. */
const layer =
  (selector: string, at = 0) =>
  async (page: Page) => {
    await page.locator(selector).nth(at).click();
    await page.locator('[role=dialog], [role=alertdialog], [role=menu], [role=listbox]').first().waitFor();
  };
/** Presses the first match and leaves it, so that its tooltip closes. */
const press = (selector: string) => async (page: Page) => {
  await page.locator(selector).first().click();
  await page.evaluate(() => (document.activeElement as HTMLElement).blur());
};
const Picker = 'main [role=combobox]';

/** What the pages show only after a choice or a press. No selector names a word, for the words change. */
const Views: Readonly<Record<string, Place>> = {
  'more sheet': { path: '/', open: layer('button[aria-haspopup=dialog]'), devices: ['phone'] },
  'account menu': { path: '/access', open: layer('[data-app-frame-bar] button[aria-haspopup=menu]') },
  'sources in rows': { path: '/sources', kept: Rows },
  'sources with no match': { path: '/sources', open: (page) => page.getByRole('searchbox').fill('zzzz') },
  'publishers dialog': {
    path: '/sources',
    open: layer('main [aria-haspopup=dialog]'),
  },
  'available in rows': { path: '/available', kept: Rows },
  'posts in rows': { path: `${Source}/posts`, kept: Rows },
  'posts with filters open': { path: `${Source}/posts`, open: press('[data-filter-summary-filters]') },
  'posts with no match': { path: `${Source}/posts?q=zzzz` },
  'posts of a type': { path: `${Source}/posts`, open: layer('[data-pill-select]') },
  'post photo': { path: `${Source}/posts/${idOf('050')}`, open: layer('[data-post-images] button') },
  'processed with filters open': { path: `${Source}/processed`, open: press('[data-filter-summary-filters]') },
  'processed with no match': { path: `${Source}/processed?q=zzzz` },
  'pass with earlier attempts': { path: ConsolePages['processed post'], open: press('main summary') },
  'run with its attempts': { path: `${Source}/runs`, open: press('main button[aria-expanded=false]') },
  'pace picker': { path: `${Source}/settings`, open: layer(Picker) },
  'pipeline overview': { path: `${Pipeline}/overview` },
  'pipeline canvas': { path: `${Pipeline}/canvas` },
  'canvas details': { path: `${Pipeline}/canvas`, open: press('[data-flow-node]'), devices: ['tablet', 'desktop'] },
  'canvas runs': { path: `${Pipeline}/canvas`, open: layer('[data-run-picker]'), devices: ['tablet', 'desktop'] },
  'stage overview': { path: `${Stage}/overview` },
  'stage canvas': { path: `${Stage}/canvas` },
  'preview schedule': { path: `${Pipeline}/overview`, open: layer('main [aria-haspopup=dialog]') },
  'follow-up schedule': { path: `${Pipeline}/overview`, open: layer('main [aria-haspopup=dialog]', 1) },
  'processing schedule': { path: `${Pipeline}/overview`, open: layer('main [aria-haspopup=dialog]', 2) },
  'stop dialog': { path: `${Pipeline}/overview`, open: layer('[data-stop-run]') },
  discoveries: { path: `/pipelines/${idOf('007')}/discoveries` },
  'discovery status picker': { path: `/pipelines/${idOf('007')}/discoveries`, open: layer(Picker) },
  'subjects calendar': { path: '/subjects', open: press('main [role=group] button[aria-pressed=false]') },
  'subjects with no match': { path: '/subjects', open: (page) => page.getByRole('searchbox').fill('zzzz') },
  'subject type picker': { path: '/subjects', open: layer(Picker) },
  'subscriber picker': { path: '/subscribers', open: layer(Picker) },
  'missing source': { path: '/sources/none' },
};

const Places: Readonly<Record<string, Place>> = {
  ...Object.fromEntries(Object.entries(ConsolePages).map(([name, path]) => [name, { path }])),
  ...Views,
};

/** What the sweep lets through, and why. Each stands in the fe sdk, so it goes once the console takes the fix. */
const Exceptions: readonly { readonly why: string; readonly matches: RegExp }[] = [
  {
    why: 'SDK `ModalClose`: 28px with no hit area from 767px up',
    matches: /^reach: button "(Close|Закрыть|Yopish)" 28x28 /,
  },
  {
    why: 'SDK `AlertModalCancel` and `AlertModalAction`: 36px high with no hit area',
    matches: /^reach: button .* · inline-flex h-9 items-center justify-center rounded-md (border|bg-primary)/,
  },
  {
    why: 'SDK `Table`: its scroll box cuts 4px off the reach of a link in the first row, which keeps 40px',
    matches: /^reach: a .* own 89% none 11% ← {2}· break-words text-primary /,
  },
  { why: 'SDK `MapLinks`: two 24px links side by side with no hit area', matches: /^reach: a .* · group\/map-link / },
  {
    why: 'SDK `ToggleGroup`, segmented: the words of the part that is not chosen read 2.9:1 in light and 4.1:1 in dark',
    matches: /^(light|dark): "(Cards|Rows)" reads /,
  },
  {
    why: 'SDK `PillSelect`: an option that matches nothing is dimmed to 2.6:1 in light and 3.9:1 in dark',
    matches: /^(light|dark): "(0|Offer|Other)" reads /,
  },
];

/** The words that read too faintly in each theme, over the page at its full height. */
async function contrastProblems(page: Page, [width, height]: Size) {
  const problems: string[] = [];
  const { full, top } = await page.evaluate(() => {
    const boxes = [...document.querySelectorAll('main, main *')];
    const hidden = boxes.map(({ scrollHeight, clientHeight }) => scrollHeight - clientHeight);
    return {
      full: innerHeight + Math.max(0, ...hidden),
      top: Math.max(0, ...boxes.map(({ scrollTop }) => scrollTop)),
    };
  });
  await page.setViewportSize({ width, height: Math.min(full, 6000) });
  for (const colorScheme of ['light', 'dark'] as const) {
    await page.emulateMedia({ colorScheme });
    await settle(page, false);
    for (const faint of await faintInks(page)) problems.push(`${colorScheme}: ${faint}`);
  }
  await page.setViewportSize({ width, height });
  await settle(page, false);
  // The full height has nothing to scroll, and an open list belongs under the button the page was scrolled to.
  await page.evaluate((from) => document.querySelector('main')?.scrollTo(0, from), top);
  return problems;
}

async function sweep(browser: Browser, place: Place, language: string, device: Device, report: (line: string) => void) {
  const errors: string[] = [];
  const [first] = Devices[device];
  const page = await openWatchedTab(browser, first, errors, { 'scfd.language': language, ...place.kept });
  await load(page, place.path, first);
  await settle(page, false);
  await expect(page.locator('html')).toHaveAttribute('lang', language);
  // Vue drops an event that is not later than its handler, so the clock moves on before the press.
  await page.clock.setFixedTime(new Date(Now.getTime() + 1000));
  await place.open?.(page);
  // What a press leaves under the pointer keeps its tooltip open.
  await page.mouse.move(0, 0);
  for (const size of Devices[device]) {
    await page.setViewportSize({ width: size[0], height: size[1] });
    await settle(page, false);
    // An open list is placed at the resize itself, before the canvas under it fits the new width.
    await page.evaluate(() => dispatchEvent(new Event('resize')));
    await settle(page, false);
    const problems = await problemsOf(page);
    if (language === 'en' && ContrastWidths.includes(size[0])) problems.push(...(await contrastProblems(page, size)));
    const findings = problems.filter((problem) => !Exceptions.some(({ matches }) => matches.test(problem)));
    for (const finding of findings) report(`${language} @${size[0]} ${finding}`);
    if (findings.length)
      await page.screenshot({ path: test.info().outputPath(`${language}-${size[0]}.png`), animations: 'disabled' });
  }
  for (const error of errors) report(`${language} ${error}`);
  await page.context().close();
}

for (const [name, place] of Object.entries(Places))
  for (const language of Languages)
    test(`${name} in ${language}: whole, apart, within reach and readable at every width`, async ({ browser }) => {
      const failures: string[] = [];
      const devices = place.devices ?? (Object.keys(Devices) as Device[]);
      await Promise.all(
        devices.map((device) => sweep(browser, place, language, device, (line) => failures.push(line))),
      );
      if (process.env.BROWSER_SUITE_DUMP)
        appendFileSync(process.env.BROWSER_SUITE_DUMP, failures.map((line) => `${name}\t${line}\n`).join(''));
      expect(failures.sort(), failures.join('\n')).toEqual([]);
    });
