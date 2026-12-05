import { appendFileSync } from 'node:fs';
import { expect, test, type Browser, type Page } from '@playwright/test';
import {
  auditReach,
  inputRulesScript,
  layoutSignature,
  neutralScrollbarsScript,
  shootPage,
  type ElementShot,
  type PageShot,
} from './Probe';
import { SidebarRowClass, allowanceFor, declaredDeviceClass, reachAllowanceFor } from './TouchDeclarations';

/**
 * The console's key routes at every size of `widths-automated.md`, under a mouse and under touch, with generic
 * assertions only (component tests live in the SDK). Three runs share each page size:
 *
 * - `mouse`: no touch.
 * - `touch`: `hasTouch` and `isMobile`, what a phone, a tablet or DevTools device mode reports.
 * - `touch rules`: a mouse, with every input media query answered as touch, so our own touch rules apply while the
 *   browser behaves as for a mouse.
 *
 * `touch` against `touch rules` isolates the browser: it must change nothing. `mouse` against `touch rules` isolates
 * our rules: every element whose own styles change (an origin) must be declared; boxes that only move are its
 * consequences. Together they cover every difference between `mouse` and `touch`.
 *
 * Each route runs as three tests, one per size group, in parallel; within a size the three runs load together.
 *
 * Every run draws no scrollbars (`neutralScrollbarsScript`): their thickness is the OS's, the same for a mouse and a
 * finger on one device, and WebKit's classic bars made the comparison differ between runs. Body-level portal layers
 * are keyed by what they are, not their order (`shootPage`).
 */

const PostSourceId = '00000000-0000-4000-8000-000000000200';
const Routes = {
  overview: `/sources/${PostSourceId}`,
  posts: `/sources/${PostSourceId}/posts`,
  runs: `/sources/${PostSourceId}/runs`,
  sources: '/sources',
} as const;

type Size = readonly [number, number];

/**
 * The table's phones and tablet in both orientations, each breakpoint edge, 1440, 2560 and the short landscape phone,
 * in three groups. Each group of a route is its own test, so Playwright runs a route's groups at once
 * (`widths-automated.md` § On every layout change: parallel batches).
 */
const SizeGroups: Readonly<Record<'phone' | 'tablet' | 'desktop', readonly Size[]>> = {
  phone: [
    [320, 568],
    [568, 320],
    [375, 667],
    [667, 375],
    [425, 926],
    [926, 425],
    [844, 390],
  ],
  tablet: [
    [768, 1024],
    [1024, 768],
    [639, 800],
    [640, 800],
    [767, 800],
    [1023, 800],
  ],
  desktop: [
    [1279, 800],
    [1280, 800],
    [1535, 900],
    [1536, 900],
    [1440, 900],
    [2560, 1440],
  ],
};

const Now = new Date('2026-11-27T09:00:00Z');
type Run = 'mouse' | 'touch' | 'touch rules';

/** A context for one run, with its input and init scripts; `load` opens a route in it. */
async function openRun(browser: Browser, run: Run, [width, height]: Size): Promise<Page> {
  const context = await browser.newContext({
    viewport: { width, height },
    deviceScaleFactor: 1,
    reducedMotion: 'reduce',
    hasTouch: run === 'touch',
    isMobile: run === 'touch',
  });
  await context.clock.setFixedTime(Now);
  await context.addInitScript({ content: neutralScrollbarsScript() });
  if (run === 'touch rules') await context.addInitScript({ content: inputRulesScript('touch') });
  return context.newPage();
}

/**
 * Sets the size and loads the route afresh: a mobile WebKit page resized in place keeps its old visual viewport, so
 * each size starts from a load, as a person opening the page on that device would.
 */
async function load(page: Page, path: string, [width, height]: Size) {
  await page.setViewportSize({ width, height });
  await page.goto(path);
  await page.waitForFunction(() => document.querySelectorAll('#root *').length > 50);
  await page.evaluate(() => document.fonts.ready);
}

/** Waits until the layout holds still: two equal signatures 120ms apart, after every image has settled. */
async function settle(page: Page, rules: boolean) {
  let last = '';
  for (let attempt = 0; attempt < 30; attempt++) {
    if (rules) await page.evaluate(() => (window as unknown as { __applyInputRules(): void }).__applyInputRules());
    const next = await page.evaluate(layoutSignature);
    if (next === last && next.endsWith(':0')) return;
    last = next;
    await page.waitForTimeout(120);
  }
}

function boxMoved(a: readonly number[], b: readonly number[]) {
  return a.some((value, index) => Math.abs(value - b[index]) > 0.5);
}

const AutoMargin = /(^|\s)-?m[setblrxy]?-auto(\s|$)/;

/** The compared styles a child inherits from its parent unless it sets its own. */
const Inherited = new Set(['font-size', 'line-height', 'font-weight', 'letter-spacing', 'color', 'white-space']);

/**
 * The styles of an element that differ in a way a person can see. Three resolved values follow the layout rather
 * than a rule, so they are not origins: an `auto` margin's length, `position: relative` with no offset (it moves
 * nothing) and `overflow` around content that does not overflow (it clips nothing).
 */
function visibleChanges(left: ElementShot, right: ElementShot, ignore: readonly string[]) {
  return Object.keys(left.style).filter((name) => {
    if (left.style[name] === right.style[name] || ignore.includes(name)) return false;
    if (name.startsWith('margin-') && AutoMargin.test(left.cls)) return false;
    const pair = [left.style[name], right.style[name]].sort().join('/');
    // `relative` with no offset draws nothing new; it only anchors a hit area. A box that moves anyway has another origin.
    if (name === 'position' && pair === 'relative/static') return false;
    if (
      name.startsWith('overflow-') &&
      /^(clip|hidden|visible)\/(clip|hidden|visible)$/.test(pair) &&
      !left.overflows &&
      !right.overflows
    )
      return false;
    return true;
  });
}

/** The elements whose own styles differ, with the styles, and how many boxes or elements differ at all. */
function compare(a: PageShot, b: PageShot, ignore: readonly string[] = []) {
  const origins: { key: string; changed: string[] }[] = [];
  let moved = 0;
  // The innermost boxes that changed size, so a failure names where the move starts.
  const sized: { key: string; depth: number; line: string }[] = [];
  const shifted: { key: string; line: string }[] = [];
  for (const key of new Set([...Object.keys(a.elements), ...Object.keys(b.elements)])) {
    const left = a.elements[key];
    const right = b.elements[key];
    if (!left || !right) {
      moved++;
      sized.push({
        key,
        depth: 1000,
        line: `${(left ?? right).tag} only in ${left ? 'the first' : 'the second'} · ${(left ?? right).cls.slice(0, 60)}`,
      });
      continue;
    }
    // A text style the element inherits, changed exactly as its parent's, is the parent's change: only the parent is an
    // origin (a field's 16px text reaches its value and icon spans).
    const parentKey = key.slice(0, Math.max(0, key.lastIndexOf('>')));
    const [parentLeft, parentRight] = [a.elements[parentKey], b.elements[parentKey]];
    const changed = visibleChanges(left, right, ignore).filter(
      (name) =>
        !(
          Inherited.has(name) &&
          parentLeft &&
          parentRight &&
          parentLeft.style[name] !== parentRight.style[name] &&
          parentLeft.style[name] === left.style[name] &&
          parentRight.style[name] === right.style[name]
        ),
    );
    if (changed.length) origins.push({ key, changed });
    if (boxMoved(left.box, right.box)) {
      moved++;
      const box = (shot: ElementShot) => shot.box.map(Math.round).join(',');
      const line = `${left.tag} [${box(left)}] → [${box(right)}] · ${left.cls.slice(0, 60)}`;
      if (boxMoved(left.box.slice(2), right.box.slice(2))) sized.push({ key, depth: key.split('>').length, line });
      else shifted.push({ key, line });
    }
  }
  const deepest = sized.sort((a, b) => b.depth - a.depth);
  const inside = deepest[0]
    ? shifted.filter((entry) => entry.key.startsWith(`${deepest[0].key}>`)).slice(0, 4)
    : shifted.slice(0, 2);
  const first = [...deepest.slice(0, 2), ...inside].map((entry) => entry.line);
  return { origins, moved, first };
}

function describe(shot: PageShot, key: string, changed: readonly string[], other: PageShot) {
  const element = shot.elements[key] ?? other.elements[key];
  const values = changed.map(
    (name) => `${name} ${other.elements[key]?.style[name]} → ${shot.elements[key]?.style[name]}`,
  );
  return `${element.tag}${element.role ? `[role=${element.role}]` : ''} "${element.label}" ${values.join(', ')} · ${element.cls.slice(0, 120)}`;
}

for (const [route, path] of Object.entries(Routes))
  for (const [group, sizes] of Object.entries(SizeGroups)) testRoute(route, path, group, sizes);

/**
 * One route at one group of sizes, as one test. Titles start with the route, so `-g posts` selects its groups.
 * Within a size the three runs load and settle together, and every assertion reads that one load.
 */
function testRoute(route: string, path: string, group: string, sizes: readonly Size[]) {
  test(`${route} (${group}): one layout under mouse and touch at every size`, async ({ browser }) => {
    const [mouse, touch, rules] = await Promise.all(
      (['mouse', 'touch', 'touch rules'] as const).map((run) => openRun(browser, run, sizes[0])),
    );
    const runs = { mouse, touch, rules };
    const names = Object.keys(runs) as (keyof typeof runs)[];
    const failures: string[] = [];
    const notes: string[] = [];
    // Which declared allowances let a difference through, so a run shows what it relied on.
    const allowed = new Set<string>();
    for (const size of sizes) {
      const at = `${route} @${size.join('x')}`;
      const loaded = await Promise.all(
        names.map(async (name) => {
          await load(runs[name], path, size);
          await settle(runs[name], name === 'rules');
          return runs[name].evaluate(shootPage);
        }),
      );
      const shots = Object.fromEntries(names.map((name, index) => [name, loaded[index]])) as Record<
        keyof typeof runs,
        PageShot
      >;
      for (const name of names) {
        const { extents, escapes } = shots[name];
        if (extents.scrollWidth > extents.clientWidth)
          failures.push(`${at} ${name}: page scrolls sideways (${extents.scrollWidth} > ${extents.clientWidth})`);
        if (extents.mainScroll > extents.mainClient)
          failures.push(
            `${at} ${name}: main scrolls sideways (${extents.mainScroll} > ${extents.mainClient}) ← ${shots[name].wide.join(' / ')}`,
          );
        for (const escape of escapes) failures.push(`${at} ${name}: ${escape} leaves the viewport sideways`);
      }

      // The browser alone: touch against our touch rules under a mouse must be identical.
      const browserOnly = compare(shots.rules, shots.touch);
      for (const { key, changed } of browserOnly.origins)
        failures.push(`${at} browser changes ${describe(shots.touch, key, changed, shots.rules)}`);
      if (!browserOnly.origins.length && browserOnly.moved)
        failures.push(
          `${at} browser moves ${browserOnly.moved} boxes with no style change, first: ${browserOnly.first.join(' / ')}`,
        );

      // Our rules: each origin declared; moved boxes are consequences of an origin.
      if (shots.mouse.deviceClass !== shots.rules.deviceClass) {
        notes.push(`${at}: ${shots.mouse.deviceClass} → ${shots.rules.deviceClass}, declared: ${declaredDeviceClass}`);
      } else {
        // A scrollbar that appears because content grew is a consequence, not an origin.
        const ours = compare(shots.mouse, shots.rules, ['scrollbar']);
        for (const { key, changed } of ours.origins) {
          const element = shots.rules.elements[key] ?? shots.mouse.elements[key];
          const allowance = allowanceFor(element, changed);
          if (allowance) allowed.add(allowance.id);
          else failures.push(`${at} undeclared ${describe(shots.rules, key, changed, shots.mouse)}`);
        }
        if (!ours.origins.length && ours.moved) failures.push(`${at} ${ours.moved} boxes differ with no style origin`);
      }

      for (const miss of await runs.touch.evaluate(auditReach, undefined)) {
        const allowance = reachAllowanceFor(miss);
        if (allowance) {
          allowed.add(allowance.id);
          continue;
        }
        failures.push(
          `${at} reach: ${miss.tag} "${miss.label}" box ${miss.box} own ${miss.own}% none ${miss.none}%${miss.core24 ? '' : ' core < 24px'}${miss.thieves.length ? ` ← ${miss.thieves.join(' / ')}` : ''} · ${miss.cls.slice(0, 120)}`,
        );
      }
    }
    for (const page of Object.values(runs)) await page.context().close();
    if (notes.length) test.info().annotations.push({ type: 'declared', description: notes.join('\n') });
    test.info().annotations.push({ type: 'allowed', description: [...allowed].sort().join(', ') });
    if (process.env.BROWSER_SUITE_DUMP) {
      const lines = [`${route} ${group} allowed: ${[...allowed].sort().join(', ')}`, ...failures];
      appendFileSync(
        process.env.BROWSER_SUITE_DUMP,
        lines.map((line) => `${test.info().project.name} ${line}\n`).join(''),
      );
    }
    expect([...new Set(failures)], failures.slice(0, 60).join('\n')).toEqual([]);
  });
}

/** The phone the drawer step opens at: under 768px wide, where the bottom bar's More tab holds the full sidebar. */
const DrawerSize: Size = [375, 667];

/**
 * The phone's navigation drawer under touch. Its sidebar rows are 44px tall in a drawer (`SidebarMenu.spec.md`
 * § Touch: "row and group toggle in a drawer: 36px → 44px tall"); the generic checks of the routes run inside it:
 * nothing scrolls sideways and every control keeps its 44px reach.
 */
test('navigation drawer: 44px rows under touch at a phone width', async ({ browser }) => {
  const page = await openRun(browser, 'touch', DrawerSize);
  const at = `navigation drawer @${DrawerSize.join('x')}`;
  const failures: string[] = [];
  const allowed = new Set<string>();
  await load(page, Routes.sources, DrawerSize);
  await settle(page, false);
  await page.getByRole('button', { name: 'More', exact: true }).click();
  await expect(page.getByRole('dialog')).toBeVisible();
  await settle(page, false);

  const rows = await page.getByRole('dialog').evaluate(
    (drawer, rowClass) =>
      [...drawer.querySelectorAll('a, button')]
        .filter((row) => (row.getAttribute('class') ?? '').includes(rowClass))
        .map((row) => ({
          label: (row.textContent ?? '').trim().replace(/\s+/g, ' ').slice(0, 40),
          height: Math.round(row.getBoundingClientRect().height * 100) / 100,
        })),
    SidebarRowClass,
  );
  if (!rows.length) failures.push(`${at}: the drawer holds no sidebar rows`);
  for (const row of rows)
    if (row.height !== 44) failures.push(`${at} row "${row.label}" ${row.height}px, declared 44px`);

  const { extents, escapes } = await page.evaluate(shootPage);
  if (extents.scrollWidth > extents.clientWidth)
    failures.push(`${at}: page scrolls sideways (${extents.scrollWidth} > ${extents.clientWidth})`);
  for (const escape of escapes) failures.push(`${at}: ${escape} leaves the viewport sideways`);
  const wide = await page
    .getByRole('dialog')
    .evaluate((drawer) =>
      [drawer, ...drawer.querySelectorAll('*')]
        .filter((box) => box.scrollWidth > box.clientWidth + 0.5 && /auto|scroll/.test(getComputedStyle(box).overflowX))
        .map((box) => `${box.tagName.toLowerCase()} (${box.scrollWidth} > ${box.clientWidth})`),
    );
  for (const box of wide) failures.push(`${at}: ${box} scrolls sideways`);

  for (const miss of await page.evaluate(auditReach, '[role=dialog]')) {
    const allowance = reachAllowanceFor(miss);
    if (allowance) {
      allowed.add(allowance.id);
      continue;
    }
    failures.push(
      `${at} reach: ${miss.tag} "${miss.label}" box ${miss.box} own ${miss.own}% none ${miss.none}%${miss.core24 ? '' : ' core < 24px'}${miss.thieves.length ? ` ← ${miss.thieves.join(' / ')}` : ''} · ${miss.cls.slice(0, 120)}`,
    );
  }
  await page.context().close();
  test.info().annotations.push({ type: 'allowed', description: [...allowed].sort().join(', ') });
  if (process.env.BROWSER_SUITE_DUMP) {
    const lines = [
      `drawer rows: ${rows.map((row) => `${row.label} ${row.height}`).join(' / ')}`,
      `drawer allowed: ${[...allowed].sort().join(', ')}`,
      ...failures,
    ];
    appendFileSync(
      process.env.BROWSER_SUITE_DUMP,
      lines.map((line) => `${test.info().project.name} ${line}\n`).join(''),
    );
  }
  expect(failures, failures.join('\n')).toEqual([]);
});
