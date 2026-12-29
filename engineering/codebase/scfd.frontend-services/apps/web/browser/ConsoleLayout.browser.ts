import { expect, test, type Browser, type Locator } from '@playwright/test';
import { reachDown, Snap } from './Probe';
import { settle } from './Settle';

/** What the source page's header, filter bar and post cards measure in a browser: the layout no unit test can see. */

const SourcePath = '/sources/00000000-0000-4000-8000-000000000200';
const Now = new Date('2026-11-27T09:00:00Z');

/** Opens a page with motion on: under reduced motion the sdk makes every change a transition, one frame behind. */
async function open(browser: Browser, path: string) {
  const context = await browser.newContext({ viewport: { width: 1440, height: 900 } });
  await context.clock.setFixedTime(Now);
  const page = await context.newPage();
  await page.goto(path);
  await page.locator('[data-source-run]').waitFor();
  await page.evaluate(() => document.fonts.ready);
  return page;
}

/** The boxes of the parts inside `root`, all read from one layout. */
async function boxesOf<Name extends string>(root: Locator, parts: Readonly<Record<Name, string>>, width?: number) {
  return root.evaluate(
    (element, [selectors, wanted]) => {
      if (wanted !== undefined) (element as HTMLElement).style.width = `${wanted}px`;
      const boxes = Object.entries(selectors as Record<string, string>).map(([name, selector]) => {
        const box = (selector === ':scope' ? element : element.querySelector(selector)!).getBoundingClientRect();
        const { x, y, width, height, right, bottom } = box;
        return [name, { x, y, width, height, right, bottom, middle: y + height / 2 }];
      });
      return Object.fromEntries(boxes);
    },
    [parts, width] as const,
  ) as Promise<Record<Name, Record<'x' | 'y' | 'width' | 'height' | 'right' | 'bottom' | 'middle', number>>>;
}

/** The header's parts at one width of its own, and its inset inside the 1px border. */
async function headerAt(header: Locator, width: number) {
  const parts = await boxesOf(
    header,
    {
      header: ':scope',
      avatar: '[data-source-avatar]',
      name: 'h1',
      trend: '[data-source-trend]',
      bars: '[data-source-trend] [data-day]',
      strip: '[data-source-strip]',
      reading: '[data-source-reading]',
      run: '[data-source-run]',
      knob: '[data-knob]',
      timing: '[data-timing]',
    },
    width,
  );
  const inset = {
    left: Math.round(parts.avatar.x - parts.header.x - 1),
    right: Math.round(parts.header.right - parts.strip.right - 1),
  };
  return { ...parts, inset };
}

test('source header: its parts follow its own width', async ({ browser }) => {
  const page = await open(browser, SourcePath);
  const header = page.locator('header[aria-label="Source"]');

  for (const [width, side] of [
    [310, 12],
    [360, 16],
    [440, 16],
    [500, 24],
    [600, 24],
    [900, 24],
  ] as const)
    expect((await headerAt(header, width)).inset, `inset at ${width}px`).toEqual({ left: side, right: side });

  const phone = await headerAt(header, 360);
  expect(phone.trend.y, 'the name keeps the first row').toBeGreaterThan(phone.avatar.bottom);
  expect(phone.strip.y, 'the controls share the second row with the trend').toBeGreaterThan(phone.avatar.bottom);
  expect(phone.reading.bottom, 'the controls stack').toBeLessThanOrEqual(phone.run.y);

  const narrow = await headerAt(header, 440);
  expect(narrow.strip.y, 'the controls stand beside the name').toBeLessThan(narrow.avatar.bottom);
  expect(narrow.trend.y, 'the trend stays under the name').toBeGreaterThan(narrow.avatar.bottom);
  expect(narrow.strip.width).toBeGreaterThanOrEqual(148);
  expect(narrow.reading.width).toBeCloseTo(narrow.run.width, 0);

  for (const width of [600, 900]) {
    const row = await headerAt(header, width);
    expect(Math.abs(row.trend.middle - row.avatar.middle), `one row at ${width}px`).toBeLessThan(2);
    expect(Math.abs(row.strip.middle - row.avatar.middle), `one row at ${width}px`).toBeLessThan(2);
    expect(Math.round(row.avatar.y - row.header.y), `16px above at ${width}px`).toBeGreaterThanOrEqual(16);
  }
  const band = await headerAt(header, 600);
  expect(band.reading.bottom, 'the controls still stack').toBeLessThanOrEqual(band.run.y);
  const wide = await headerAt(header, 900);
  expect(wide.reading.right, 'the controls stand side by side').toBeLessThanOrEqual(wide.run.x);
  expect([wide.reading.width, wide.run.width]).toEqual([160, 160]);
  expect(Math.round(wide.header.height)).toBe(Math.round(wide.run.height) + 32 + 2);

  expect([wide.avatar.width, wide.avatar.height]).toEqual([40, 40]);
  expect(wide.bars.height, 'the bars are as tall as the avatar').toBe(40);

  await header.evaluate((element) => (element.style.width = '220px'));
  await expect(header.locator('[data-source-trend]')).toBeHidden();
  await page.context().close();
});

test('source header: a long name trims to one line, and the words keep clear of the knob', async ({ browser }) => {
  const page = await open(browser, SourcePath);
  const header = page.locator('header[aria-label="Source"]');
  await header.locator('h1').evaluate((name) => (name.textContent = 'A very long name of a source '.repeat(4)));
  const { name, knob, timing } = await headerAt(header, 440);
  expect(name.height).toBe(24);
  expect(timing.x).toBeGreaterThanOrEqual(knob.right);
  await page.context().close();
});

test('filter pills: a 40px track holds 32px pills, 4px inside its edge and 4px apart', async ({ browser }) => {
  const page = await open(browser, `${SourcePath}/posts`);
  const track = page.getByRole('group', { name: 'Sort posts' });
  const { outer, first, second } = await boxesOf(track, {
    outer: ':scope',
    first: '[data-filter-option]',
    second: '[data-filter-option="collected"]',
  });
  expect([outer.height, first.height, second.height]).toEqual([40, 32, 32]);
  expect([first.x - outer.x, first.y - outer.y, second.x - first.right].map(Math.round)).toEqual([4, 4, 4]);
  await page.context().close();
});

test('filter pills: a strip narrower than the pills shrinks the track, and its pills scroll inside it', async ({
  browser,
}) => {
  const page = await open(browser, `${SourcePath}/posts`);
  const track = page.getByRole('group', { name: 'Sort posts' });
  const pill = track.locator('[data-filter-option]').first();
  const { width } = (await pill.boundingBox())!;
  const strip = await track.evaluate((element) => {
    element.parentElement!.style.width = '240px';
    const { left, right } = element.parentElement!.getBoundingClientRect();
    const box = element.getBoundingClientRect();
    return { isInside: box.left >= left && box.right <= right, scrolls: element.scrollWidth > element.clientWidth };
  });
  expect(strip).toEqual({ isInside: true, scrolls: true });
  expect((await pill.boundingBox())!.width, 'a pill keeps its label whole').toBe(width);
  await page.context().close();
});

test('processed cards: the fade starts 2rem above the text and reaches the foot of the cover', async ({ browser }) => {
  const page = await open(browser, `${SourcePath}/processed`);
  const cover = page.locator('article:has([data-processed-link]) header').first();
  const { foot, fade, title } = await boxesOf(cover, {
    foot: ':scope',
    fade: '[data-media-fade]',
    title: '[data-processed-link]',
  });
  expect(Math.round(title.y - fade.y)).toBe(32);
  expect([fade.x, fade.right, fade.bottom].map(Math.round)).toEqual([foot.x, foot.right, foot.bottom].map(Math.round));
  expect(Math.round((foot.width / foot.height) * 100)).toBe(80);
  await page.context().close();
});

test('post cards: the whole card opens the post, and its controls and arrows stay above the link', async ({
  browser,
}) => {
  for (const [path, link, cards] of [
    ['posts', '[data-post-link]', '[aria-label="Posts"] > li'],
    ['processed', '[data-processed-link]', 'article:has([data-processed-link])'],
  ] as const) {
    const page = await open(browser, `${SourcePath}/${path}`);
    const card = page
      .locator(cards)
      .filter({ has: page.locator('img') })
      .first();
    await card.scrollIntoViewIfNeeded();
    const hits = await card.evaluate((element, selector) => {
      const box = element.getBoundingClientRect();
      const at = (x: number, y: number) => document.elementFromPoint(x, y);
      const target = element.querySelector('[data-open-original]')!.getBoundingClientRect();
      return {
        middle: !!at(box.left + box.width / 2, box.top + box.height / 2)?.closest(selector),
        original: !!at(target.left + target.width / 2, target.top + target.height / 2)?.closest('[data-open-original]'),
      };
    }, link);
    expect(hits, path).toEqual({ middle: true, original: true });
    const [outer, control] = [await card.boundingBox(), await card.locator('[data-open-original]').boundingBox()];
    const corner = [control!.y - outer!.y, outer!.x + outer!.width - control!.x - control!.width];
    for (const inset of corner) expect(inset, `${path} original link's corner`).toBeLessThanOrEqual(16);
    await page.context().close();
  }
});

test('post rows: the section and dates columns leave by the tab’s own width', async ({ browser }) => {
  const page = await open(browser, `${SourcePath}/posts`);
  await page.getByRole('button', { name: 'Rows' }).first().click();
  const table = page.getByRole('table', { name: 'Posts' });
  const cells = table.locator('[role="rowgroup"] > [role="row"]').first().locator('[role="cell"]');
  const shown = () => cells.evaluateAll((all) => all.map((cell) => cell.getBoundingClientRect().width > 0));
  expect(await shown()).toEqual([true, true, true, true]);
  await page.locator('[data-source-filter-bar]').evaluate((bar) => (bar.parentElement!.style.width = '600px'));
  await expect.poll(shown).toEqual([true, true, false, false]);
  await page.context().close();
});

/** Opens a page under touch and waits until it holds still: a reach read while the head still grows is too short. */
async function openUnderTouch(browser: Browser, path: string, width: number) {
  const context = await browser.newContext({
    viewport: { width, height: 844 },
    hasTouch: true,
    isMobile: true,
    reducedMotion: 'reduce',
  });
  await context.clock.setFixedTime(Now);
  const page = await context.newPage();
  await page.goto(path);
  await page.locator('[data-run-stage], [data-post-age]').first().waitFor();
  await page.evaluate(() => document.fonts.ready);
  await settle(page, false);
  return page;
}

test('runs: a finger reaches the stage label and the finding 24px high, a card’s run link 44px', async ({
  browser,
}) => {
  for (const width of [390, 1280]) {
    const page = await openUnderTouch(browser, `${SourcePath}/runs`, width);
    const row = page.getByRole('table', { name: 'Runs' }).getByRole('row').nth(1);
    const stage = await row.locator('[data-run-stage]').evaluate(reachDown);
    expect(stage.height, `stage label at ${width}px`).toBeGreaterThanOrEqual(24 - Snap);
    expect(stage.above, `nothing taken from the section link at ${width}px`).toBeLessThanOrEqual(1);
    const finding = await row.getByRole('cell').last().locator('[tabindex="0"]').evaluate(reachDown);
    expect(finding.height, `finding at ${width}px`).toBeGreaterThanOrEqual(24 - Snap);
    // In the card layout the run's own link is 44px high in itself, not the time pill alone.
    if (width === 390) {
      const link = await row.getByRole('link', { name: /run audit$/ }).boundingBox();
      expect(link!.height, 'the run audit link').toBeGreaterThanOrEqual(44);
    }
    await page.context().close();
  }
});

test('post cards: a finger reaches a date pill 44px high, and no more than half the gap above it', async ({
  browser,
}) => {
  const page = await openUnderTouch(browser, `${SourcePath}/posts`, 390);
  const pill = page.locator('[data-post-card] [data-post-age]').first();
  await pill.waitFor();
  const { height, above } = await pill.evaluate(reachDown);
  expect(height).toBeGreaterThanOrEqual(44 - Snap);
  expect(above, 'the title link above keeps its words').toBeLessThanOrEqual(4 + 2 * Snap);
  await page.context().close();
});
