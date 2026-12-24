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

/** The console's key routes at every size, under a mouse, under touch and under touch rules (a mouse, our rules). */

const ContentSourceId = '00000000-0000-4000-8000-000000000200';
const Routes = {
  overview: `/sources/${ContentSourceId}`,
  posts: `/sources/${ContentSourceId}/posts`,
  runs: `/sources/${ContentSourceId}/runs`,
  sources: '/sources',
} as const;

type Size = readonly [number, number];

/** The sizes of `widths-automated.md` in three groups; each group of a route is its own test. */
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

/** Sets the size and loads the route afresh, as a person opening the page on that device would. */
async function load(page: Page, path: string, [width, height]: Size) {
  await page.setViewportSize({ width, height });
  await page.goto(path);
  await page.waitForFunction(() => document.querySelectorAll('#root *').length > 50);
  await page.evaluate(() => document.fonts.ready);
}

/** Waits until the layout holds still: two equal signatures 120ms apart, with no image, animation or transition on. */
async function settle(page: Page, rules: boolean) {
  let last = '';
  for (let attempt = 0; attempt < 30; attempt++) {
    if (rules) await page.evaluate(() => (window as unknown as { __applyInputRules(): void }).__applyInputRules());
    const next = await page.evaluate(layoutSignature);
    if (next === last && next.endsWith(':0')) return;
    last = next;
    await page.waitForTimeout(120);
  }
  throw new Error(`The layout of ${page.url()} never settled; its last signature was ${last}.`);
}

function boxMoved(a: readonly number[], b: readonly number[]) {
  return a.some((value, index) => Math.abs(value - b[index]) > 0.5);
}

const AutoMargin = /(^|\s)-?m[setblrxy]?-auto(\s|$)/;

/** The compared styles a child inherits from its parent unless it sets its own. */
const Inherited = new Set(['font-size', 'line-height', 'font-weight', 'letter-spacing', 'color', 'white-space']);

/** The styles of an element that differ in a way a person can see, leaving out the values the layout decides. */
function visibleChanges(left: ElementShot, right: ElementShot, ignore: readonly string[]) {
  return Object.keys(left.style).filter((name) => {
    if (left.style[name] === right.style[name] || ignore.includes(name)) return false;
    if (name.startsWith('margin-') && AutoMargin.test(left.cls)) return false;
    const pair = [left.style[name], right.style[name]].sort().join('/');
    // `relative` with no offset only anchors a hit area; a box that moves anyway has another origin.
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
    // A text style inherited and changed exactly as the parent's is the parent's change: only the parent is an origin.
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

/** One route at one group of sizes, as one test; titles start with the route, so `-g posts` selects its groups. */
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

/** The phone's bottom bar: every label shows in full, in portrait and landscape. */
test('bottom bar: no label is cut at a phone size', async ({ browser }) => {
  const page = await openRun(browser, 'touch', SizeGroups.phone[0]!);
  const failures: string[] = [];
  for (const size of SizeGroups.phone) {
    await load(page, Routes.sources, size);
    await settle(page, false);
    const labels = await page.locator('nav[aria-label="Console"] li:visible').evaluateAll((items) =>
      items.map((item) => {
        const words = document.createRange();
        words.selectNodeContents(item);
        const [text, box] = [words.getBoundingClientRect(), item.getBoundingClientRect()];
        return { label: item.textContent?.trim(), isCut: text.left < box.left - 0.5 || text.right > box.right + 0.5 };
      }),
    );
    expect(labels).toHaveLength(5);
    for (const { label } of labels.filter((item) => item.isCut)) failures.push(`${label} @${size.join('x')} is cut`);
  }
  await page.context().close();
  expect(failures, failures.join('\n')).toEqual([]);
});

/** The phone's top bar on a post page: the crumb back to its source shows in full, and only the title trims. */
test('phone trail: the source crumb is not cut at a phone size', async ({ browser }) => {
  const page = await openRun(browser, 'touch', SizeGroups.phone[0]!);
  await load(page, Routes.posts, SizeGroups.phone[0]!);
  const post = await page.locator(`a[href^="${Routes.posts}/"]`).first().getAttribute('href');
  const failures: string[] = [];
  let shown = 0;
  for (const size of SizeGroups.phone) {
    await load(page, post!, size);
    await settle(page, false);
    const crumbs = await page
      .locator('nav[aria-label="Breadcrumb"].not-phone\\:hidden a:visible')
      .evaluateAll((links) =>
        links.map((link) => {
          // The label trims inside its own span, so the widest overflow within the link counts.
          const cut = [link, ...link.querySelectorAll('span')].find((part) => part.scrollWidth > part.clientWidth);
          return { label: link.textContent?.trim(), words: cut?.scrollWidth ?? 0, box: cut?.clientWidth ?? 0 };
        }),
      );
    shown += crumbs.length;
    for (const { label, words, box } of crumbs)
      if (words > box) failures.push(`${label} @${size.join('x')}: ${words}px of words in ${box}px`);
  }
  await page.context().close();
  expect(shown).toBeGreaterThan(0);
  expect(failures, failures.join('\n')).toEqual([]);
});

/** The phone the drawer step opens at: under 768px wide, where the bottom bar's More tab holds the full sidebar. */
const DrawerSize: Size = [375, 667];

/** The phone's navigation drawer under touch: the generic checks of the routes run inside it. */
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

/** The layout check waits for what still moves the layout: a transition changes no scroll size the signature reads. */
test('settle: returns only after a running transition ended', async ({ page }) => {
  await page.setContent(
    '<main style="height: 100px; overflow: hidden"><div style="padding-left: 200px; transition: padding-left 1s">x</div></main>',
  );
  await page.locator('div').evaluate((box) => {
    getComputedStyle(box).getPropertyValue('padding-left');
    (box as HTMLElement).style.paddingLeft = '0';
  });

  await settle(page, false);

  expect(await page.locator('div').evaluate((box) => getComputedStyle(box).paddingLeft)).toBe('0px');
});

test('settle: fails a page whose layout never holds still', async ({ page }) => {
  await page.setContent('<main></main>');
  await page.evaluate(() => setInterval(() => document.querySelector('main')!.append(document.createElement('p')), 20));

  await expect(settle(page, false)).rejects.toThrow('never settled');
});

test('settle: does not wait for a lazy image far below the screen, which the browser never loads', async ({ page }) => {
  await page.setContent(
    '<main><div style="height: 20000px"></div><img loading="lazy" src="data:image/svg+xml,<svg xmlns=%22http://www.w3.org/2000/svg%22/>"></main>',
  );

  await settle(page, false);
});
