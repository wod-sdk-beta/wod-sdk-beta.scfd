import { expect, type Browser, type Locator } from '@playwright/test';
import { Desktop, Now, openTab, PhoneWidth, sizeOf, test } from './OpenTab';
import { reachDown, Snap } from './Probe';
import { settle } from './Settle';

/** What the source page's header, filter bar and post cards measure in a browser: the layout no unit test can see. */

const SourcePath = '/sources/00000000-0000-4000-8000-000000000200';
/** The demo's source whose processing never ends. */
const RunningSourcePath = '/sources/00000000-0000-4000-8000-000000000203';

/** Under reduced motion the sdk makes every change a transition, one frame behind. */
const Motion = { reducedMotion: 'no-preference' } as const;

/** Opens a page with motion on. */
async function open(browser: Browser, path: string) {
  const page = await openTab(browser, Desktop, Motion);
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
});

test('source header: a long name trims to one line, and the words keep clear of the knob', async ({ browser }) => {
  const page = await open(browser, SourcePath);
  const header = page.locator('header[aria-label="Source"]');
  await header.locator('h1').evaluate((name) => (name.textContent = 'A very long name of a source '.repeat(4)));
  const { name, knob, timing } = await headerAt(header, 440);
  expect(name.height).toBe(24);
  expect(timing.x).toBeGreaterThanOrEqual(knob.right);
});

test('source header: the time of a run at work stays whole and clear of the trend, in every language', async ({
  browser,
}) => {
  for (const locale of ['en-US', 'ru-RU', 'uz-UZ']) {
    const page = await openTab(browser, Desktop, { ...Motion, locale });
    await page.goto(RunningSourcePath);
    const header = page.locator('header:has([data-source-run])');
    const words = header.locator('[data-knob-words]');
    // The demo dates its runs as it starts, so the time moves only after that.
    await expect(words).toContainText(' · 1');
    await page.clock.setFixedTime(new Date(Now.getTime() + 64 * 60_000));
    await expect(words).toContainText(/ · 1\D+5\D/, { timeout: 15_000 });
    await page.evaluate(() => document.fonts.ready);
    for (const width of [286, 310, 341, 356, 391, 440, 500, 560, 608, 640, 780, 1000]) {
      const { trend, run, knob, time } = await boxesOf(
        header,
        {
          trend: '[data-source-trend]',
          run: '[data-source-run]',
          knob: '[data-knob]',
          time: '[data-knob-words] [title] > :last-child',
        },
        width,
      );
      const place = `${locale} at ${width}px`;
      expect(run.x, `the control beside the trend, ${place}`).toBeGreaterThanOrEqual(trend.right);
      expect(time.x, `the time inside the control, ${place}`).toBeGreaterThan(run.x);
      expect(time.right, `the time clear of the knob, ${place}`).toBeLessThanOrEqual(knob.x);
    }
    await page.context().close();
  }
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
});

test('post cards: the blur starts 2rem above the text and reaches the foot of the card', async ({ browser }) => {
  const page = await open(browser, `${SourcePath}/posts`);
  const card = page.locator('[data-post-card]:has([data-post-image]):not(:has([data-listing-category]))').first();
  await card.locator('[data-post-link]').evaluate((title) => (title.textContent = 'A long title of a post '.repeat(4)));
  const { panel, blur, title } = await boxesOf(card, {
    panel: '[data-media-card-panel]',
    blur: '[data-media-card-panel] > [aria-hidden="true"]',
    title: '[data-post-link]',
  });
  expect(Math.round(title.y - blur.y)).toBe(32);
  expect([blur.x, blur.right, blur.bottom].map(Math.round)).toEqual(
    [panel.x, panel.right, panel.bottom].map(Math.round),
  );
});

test('processed cards: no stats footer, and the provider mark’s hover lists each pass', async ({ browser }) => {
  const page = await open(browser, `${SourcePath}/processed`);
  const cards = page.locator('article:has([data-processed-link])');
  await expect(cards.first()).toBeVisible();
  await expect(cards.locator('footer')).toHaveCount(0);
  // A pass is told as `gpt-5-mini · $0.0005 · 3.1s · 1.4k tok · p2`; none of it stands on a card.
  for (const words of await cards.allInnerTexts()) expect(words).not.toMatch(/\$\d+\.\d+|\btok\b/);
  const card = cards.filter({ has: page.locator('[data-line]') }).first();
  await card.locator('[data-provider-pill]').hover();
  const passes = page.getByRole('tooltip').first();
  for (const pass of ['tags', 'event']) await expect(passes).toContainText(new RegExp(`${pass} .+ tok · p\\d`));
});

test('processed cards: the body opens the card’s page, while ↗, the pills and the map icons keep their press', async ({
  browser,
}) => {
  const page = await open(browser, `${SourcePath}/processed`);
  // The original and the maps are other sites: the suite answers for them.
  await page.context().route(
    (url) => url.hostname !== 'localhost',
    (route) => route.fulfill({ contentType: 'text/html', body: 'another site' }),
  );
  const card = page
    .locator('article')
    .filter({ has: page.locator('a[data-map-provider]') })
    .filter({ has: page.getByRole('img', { name: /unsure/ }) })
    .first();
  await card.scrollIntoViewIfNeeded();
  const list = page.url();
  const post = (await card.locator('[data-processed-link]').getAttribute('href'))!;

  for (const control of ['[data-open-original]', 'a[data-map-provider="yandex"]', 'a[data-map-provider="google"]']) {
    const target = (await card.locator(control).getAttribute('href'))!;
    const [other] = await Promise.all([page.waitForEvent('popup'), card.locator(control).click()]);
    await expect(other, control).toHaveURL(new URL(target).href);
    await other.close();
    expect(page.url(), control).toBe(list);
  }
  for (const [pill, words] of [
    ['[data-provider-pill]', 'answered'],
    ['[role="img"][aria-label*="unsure"]', '→'],
  ] as const) {
    await card.locator(pill).hover();
    await expect(page.getByRole('tooltip').filter({ hasText: words }).first(), pill).toBeVisible();
    await card.locator(pill).click();
    expect(page.url(), pill).toBe(list);
  }
  const line = (await card.locator('[data-line="name"]').boundingBox())!;
  await page.mouse.click(line.x + line.width / 2, line.y + line.height / 2);
  await expect(page).toHaveURL(new URL(post, list).href);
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
  await expect.poll(shown).toEqual([true, true, true, true]);
  await page.locator('[data-source-filter-bar]').evaluate((bar) => (bar.parentElement!.style.width = '600px'));
  await expect.poll(shown).toEqual([true, true, false, false]);
});

/** Opens a page under touch and waits until it holds still: a reach read while the head still grows is too short. */
async function openUnderTouch(browser: Browser, path: string, width: number) {
  const page = await openTab(browser, sizeOf(width), { hasTouch: true });
  await page.goto(path);
  await page.locator('[data-run-stage], [data-post-age]').first().waitFor();
  await page.evaluate(() => document.fonts.ready);
  await settle(page, false);
  return page;
}

test('runs: a finger reaches the stage label and the finding 24px high, a card’s run link 44px', async ({
  browser,
}) => {
  for (const width of [PhoneWidth, 1280]) {
    const page = await openUnderTouch(browser, `${SourcePath}/runs`, width);
    const row = page.getByRole('table', { name: 'Runs' }).getByRole('row').nth(1);
    const stage = await row.locator('[data-run-stage]').evaluate(reachDown);
    expect(stage.height, `stage label at ${width}px`).toBeGreaterThanOrEqual(24 - Snap);
    expect(stage.above, `nothing taken from the section link at ${width}px`).toBeLessThanOrEqual(1);
    const finding = await row.getByRole('cell').last().locator('[tabindex="0"]').evaluate(reachDown);
    expect(finding.height, `finding at ${width}px`).toBeGreaterThanOrEqual(24 - Snap);
    // In the card layout the run's own link is 44px high in itself, not the time pill alone.
    if (width === PhoneWidth) {
      const link = await row.getByRole('link', { name: /run audit$/ }).boundingBox();
      expect(link!.height, 'the run audit link').toBeGreaterThanOrEqual(44);
    }
    await page.context().close();
  }
});

test('post cards: a finger reaches a date pill 44px high, and no more than half the gap above it', async ({
  browser,
}) => {
  const page = await openUnderTouch(browser, `${SourcePath}/posts`, PhoneWidth);
  const pill = page.locator('[data-post-card] [data-post-age]').first();
  await pill.waitFor();
  const { height, above } = await pill.evaluate(reachDown);
  expect(height).toBeGreaterThanOrEqual(44 - Snap);
  expect(above, 'the title link above keeps its words').toBeLessThanOrEqual(4 + 2 * Snap);
});
