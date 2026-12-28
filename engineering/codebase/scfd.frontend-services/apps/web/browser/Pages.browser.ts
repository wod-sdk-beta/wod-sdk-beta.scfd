import { expect, test, type Browser, type Page } from '@playwright/test';
import { auditReach, cutBoxes, neutralScrollbarsScript, shootPage } from './Probe';
import { load, settle } from './Settle';

/** Every page of the router at a phone, a tablet and a desktop width, with the checks that hold for any page. */

const id = (end: string) => `00000000-0000-4000-8000-000000000${end}`;
const source = `/sources/${id('200')}`;
const pipeline = `/pipelines/${id('008')}`;
const stage = `${pipeline}/stages/postContentProcessing`;

/** A page of each route of `Routes.ts`, over demo ids; the post `065` is the one whose tags SCFD gave up on. */
const Paths = {
  home: '/',
  sources: '/sources',
  available: '/available',
  source,
  'source posts': `${source}/posts`,
  'source post': `${source}/posts/${id('051')}`,
  'source processed': `${source}/processed`,
  'processed post': `${source}/processed/${id('051')}`,
  'parked post': `${source}/processed/${id('065')}`,
  'source runs': `${source}/runs`,
  'source pipelines': `${source}/pipelines`,
  'source run': `/sources/${id('203')}/pipelines/${id('088')}`,
  'source settings': `${source}/settings`,
  pipelines: '/pipelines',
  pipeline,
  'pipeline logs': `${pipeline}/logs`,
  'pipeline discoveries': `${pipeline}/discoveries`,
  'pipeline run': `${pipeline}/runs/${id('088')}`,
  'preview stage': `${pipeline}/stages/postPreviewCapture`,
  'follow-up stage': `${pipeline}/stages/postFollowUpCapture`,
  stage,
  'stage logs': `${stage}/logs`,
  'stage discoveries': `${stage}/discoveries`,
  'stage run': `${stage}/runs/${id('088')}`,
  subjects: '/subjects',
  subject: `/subjects/${id('900')}`,
  subscribers: '/subscribers',
  access: '/access',
  media: '/settings/media',
} as const;

const Sizes = [
  [320, 568],
  [768, 1024],
  [1440, 900],
] as const;

const Now = new Date('2026-11-27T09:00:00Z');

/** A context at one width, under touch below a desktop, that records what the page logs as an error. */
async function open(browser: Browser, width: number, height: number, errors: string[]): Promise<Page> {
  const context = await browser.newContext({
    viewport: { width, height },
    deviceScaleFactor: 1,
    reducedMotion: 'reduce',
    hasTouch: width < 1440,
    isMobile: width < 1440,
  });
  await context.clock.setFixedTime(Now);
  await context.addInitScript({ content: neutralScrollbarsScript() });
  const page = await context.newPage();
  page.on('console', (message) => {
    if (message.type() === 'error') errors.push(`@${width} console: ${message.text().slice(0, 200)}`);
  });
  page.on('pageerror', (error) => errors.push(`@${width} error: ${error.message.slice(0, 200)}`));
  return page;
}

/** What is wrong with the loaded page: it scrolls sideways, cuts or overlaps something, or leaves a control unnamed. */
async function problemsOf(page: Page) {
  const problems: string[] = [];
  const { extents, escapes, wide } = await page.evaluate(shootPage);
  if (extents.scrollWidth > extents.clientWidth)
    problems.push(`page scrolls sideways (${extents.scrollWidth} > ${extents.clientWidth})`);
  if (extents.mainScroll > extents.mainClient)
    problems.push(`main scrolls sideways (${extents.mainScroll} > ${extents.mainClient}) ← ${wide.join(' / ')}`);
  for (const escape of escapes) problems.push(`${escape} leaves the viewport sideways`);
  for (const box of await page.evaluate(cutBoxes)) problems.push(`cut: ${box}`);
  for (const role of ['button', 'link', 'combobox', 'searchbox', 'textbox', 'tab', 'checkbox', 'switch'] as const)
    for (const unnamed of await page.getByRole(role, { name: /^$/ }).all())
      problems.push(`${role} without a name: ${await unnamed.evaluate((element) => element.outerHTML.slice(0, 160))}`);
  // Another control takes part of the 24px square at a control's centre: the two overlap or crowd each other.
  for (const { tag, label, box, cls, coreThieves } of await page.evaluate(auditReach, undefined))
    if (coreThieves.length)
      problems.push(`overlap: ${tag} "${label}" ${box} ← ${coreThieves.join(' / ')} · ${cls.slice(0, 120)}`);
  return problems;
}

for (const [name, path] of Object.entries(Paths))
  test(`page ${name}: nothing sideways, cut, overlapping or unnamed, and no error`, async ({ browser }) => {
    const failures: string[] = [];
    await Promise.all(
      Sizes.map(async ([width, height]) => {
        const page = await open(browser, width, height, failures);
        await load(page, path, [width, height]);
        await settle(page, false);
        await expect(page.locator('main h1, main h2').first()).toBeVisible();
        for (const problem of await problemsOf(page)) failures.push(`@${width} ${problem}`);
        await page.context().close();
      }),
    );
    expect(failures.sort(), failures.join('\n')).toEqual([]);
  });
