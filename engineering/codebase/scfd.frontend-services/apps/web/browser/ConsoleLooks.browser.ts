import { expect, type Browser, type Locator, type Page } from '@playwright/test';
import { leastContrast } from './Contrast';
import { openTab, Phone, PhoneWidth, sizeOf, test } from './OpenTab';
import { reachDown, Snap } from './Probe';
import { settle } from './Settle';

/** What the console looks like where no state says it: rings, reach, columns, trims and what takes no room. */

const id = (end: string) => `00000000-0000-4000-8000-000000000${end}`;
const source = (end: string) => `/sources/${id(end)}`;
const Afisha = source('200');
const Pipeline = `/pipelines/${id('008')}`;

/** Opens a page at one width and waits until it holds still. */
async function open(browser: Browser, path: string, width: number, colorScheme: 'light' | 'dark' = 'light') {
  const page = await openTab(browser, sizeOf(width), { colorScheme });
  await page.goto(path);
  await page.locator('main h1, main h2').first().waitFor();
  await page.evaluate(() => document.fonts.ready);
  // Boxes read while a transition runs belong to two layouts.
  await settle(page, false);
  return page;
}

/** Shows a part from `Harness.ts`, which the suite's build serves, over a loaded page and returns its box. */
async function harness(page: Page, part: string, props: object, width: number) {
  const call = `show(${JSON.stringify(part)}, ${JSON.stringify(props)}, ${width})`;
  await page.evaluate(`import('/harness.js').then((harness) => harness.${call})`);
  const box = page.locator('[data-harness]');
  await box.locator('*').first().waitFor();
  return box;
}

const boxOf = async (target: Locator) => (await target.boundingBox())!;

const cssOf = (target: Locator, property: string, pseudo?: string) =>
  target.evaluate(
    (element, [name, part]) => getComputedStyle(element, part).getPropertyValue(name!),
    [property, pseudo],
  );

/** Whether a box holds all of its words: nothing runs past its sides, so nothing is trimmed. */
const isWhole = (target: Locator) => target.evaluate((element) => element.scrollWidth <= element.clientWidth + 1);

test('trail: full crumbs on a desktop, the short one on a phone, long names trimmed inside the bar', async ({
  browser,
}) => {
  const desktop = await open(browser, Afisha, 1440);
  await expect(desktop.locator('[data-trail="full"]')).toBeVisible();
  for (const short of await desktop.locator('[data-trail="short"]').all()) await expect(short).toBeHidden();

  const phone = await open(browser, Afisha, PhoneWidth);
  await expect(phone.locator('[data-trail="full"]')).toBeHidden();
  const trail = phone.locator('nav[data-trail="short"]');
  const [parent, current] = [trail.locator('li').first(), trail.locator('[aria-current="page"]')];
  const [{ width: parentWidth }, { height }] = [await boxOf(parent), await boxOf(trail)];
  await current.locator('span span').evaluate((label) => (label.textContent = 'A very long section name '.repeat(4)));
  const [bar, last] = [await boxOf(trail), await boxOf(current)];
  expect(last.x + last.width, 'the current crumb ends inside the trail').toBeLessThanOrEqual(bar.x + bar.width + 1);
  expect(bar.x + bar.width).toBeLessThanOrEqual(PhoneWidth);
  expect(bar.height, 'the trail stays on one line').toBe(height);
  expect((await boxOf(parent)).width, 'the crumb above keeps its name').toBe(parentWidth);
  await parent.locator('span span').evaluate((label) => (label.textContent = 'A very long publisher name '.repeat(4)));
  expect((await boxOf(parent)).width, 'and takes half the trail at most').toBeLessThanOrEqual(bar.width / 2 + 1);

  const plain = await open(browser, '/sources', PhoneWidth);
  const title = plain.locator('p[data-trail="short"]');
  const before = await boxOf(title);
  await title.evaluate((element) => (element.textContent = 'A very long page title '.repeat(5)));
  const after = await boxOf(title);
  expect(after.height, 'the title trims to one line').toBe(before.height);
  expect(after.x + after.width).toBeLessThanOrEqual(PhoneWidth);
});

test('view switch: in the top bar on a desktop, above the page on a phone as icons that keep their names', async ({
  browser,
}) => {
  for (const [width, inBar] of [
    [1440, true],
    [PhoneWidth, false],
  ] as const) {
    const page = await open(browser, '/sources', width);
    const view = page.getByRole('group', { name: 'View' });
    await expect(view).toHaveCount(1);
    expect(await view.evaluate((element) => !!element.closest('[data-app-frame-bar]')), `at ${width}px`).toBe(inBar);
    const words = view.getByRole('button', { name: 'Cards' }).getByText('Cards', { exact: true });
    const { width: wordsWidth } = await boxOf(words);
    if (inBar) expect(wordsWidth).toBeGreaterThan(20);
    else expect(wordsWidth, 'the icon alone').toBeLessThanOrEqual(1);
    await page.context().close();
  }
  const page = await open(browser, '/access', PhoneWidth);
  const gap = await page
    .locator('main > div > div')
    .first()
    .evaluate((column) => {
      const first = [...column.children].find((child) => child.getBoundingClientRect().height > 0)!;
      return first.getBoundingClientRect().top - column.getBoundingClientRect().top;
    });
  expect(gap, 'a page with no view switch gives it no room').toBe(0);
});

test('phone top bar: the mark, the page’s title and the profile, and no other control', async ({ browser }) => {
  for (const [path, title] of [
    ['/sources', 'Content sources'],
    [Afisha, 'Afisha'],
  ] as const) {
    const page = await open(browser, path, PhoneWidth);
    const bar = page.locator('[data-app-frame-bar]');
    const mark = bar.getByRole('link', { name: 'SCFD home' });
    const words = bar.locator('[data-trail="short"]');
    const profile = bar.getByRole('button', { name: /^Account menu/ });
    for (const part of [mark, words, profile]) await expect(part, path).toBeVisible();
    await expect(words).toContainText(title);
    await expect(bar.getByRole('button')).toHaveCount(1);
    const [first, middle, last] = [await boxOf(mark), await boxOf(words), await boxOf(profile)];
    expect(first.x + first.width, `${path}: the mark leads`).toBeLessThanOrEqual(middle.x);
    expect(middle.x + middle.width, `${path}: the title sits between`).toBeLessThanOrEqual(last.x);
    expect(last.x + last.width, `${path}: the profile ends inside the bar`).toBeLessThanOrEqual(PhoneWidth);
    await page.context().close();
  }
});

test('keyboard focus: a 2px ring on a link, a tile, a subject row and a calendar entry', async ({ browser }) => {
  // Under reduced motion every change is a transition, one frame behind, so the ring is read until it settles.
  const expectRing = async (page: Page, target: Locator, name: string, pseudo?: string) => {
    await page.keyboard.press('Tab');
    await target.focus();
    const ring = async () => [
      await cssOf(target, 'outline-style', pseudo),
      await cssOf(target, 'outline-width', pseudo),
    ];
    await expect.poll(ring, name).toEqual(['solid', '2px']);
  };
  for (const [path, target] of [
    [`/subjects/${id('900')}`, (page: Page) => page.getByRole('link', { name: 'All subjects' })],
    [`${Pipeline}/overview`, (page: Page) => page.locator('[data-run-facts] a').first()],
    ['/settings/media', (page: Page) => page.locator('[data-tile]').first()],
  ] as const) {
    const page = await open(browser, path, 1440);
    await expectRing(page, target(page), path);
    await page.context().close();
  }

  const page = await open(browser, '/subjects', 1440);
  const row = page.getByRole('list', { name: 'Subjects' }).getByRole('listitem').first();
  await expectRing(page, row.getByRole('link'), 'the subject row', '::after');
  // The row's link covers the whole row.
  const atRowEnd = await row.evaluate((element) => {
    const box = element.getBoundingClientRect();
    return !!document.elementFromPoint(box.right - 8, box.bottom - 8)?.closest('a');
  });
  expect(atRowEnd).toBe(true);
  await page.getByRole('button', { name: 'Calendar' }).click();
  const entry = page.locator('section[aria-label] li a').first();
  await entry.waitFor();
  await expectRing(page, entry, 'the calendar entry', '::after');
});

test('media tiles: a finger reaches 44px, a long label wraps, the code reads quieter, states look apart', async ({
  browser,
}) => {
  const page = await open(browser, '/settings/media', PhoneWidth);
  const [chosen, other] = [
    page.locator('[data-tile][aria-pressed="true"]').first(),
    page.locator('[data-tile][aria-pressed="false"]').first(),
  ];
  expect((await chosen.evaluate(reachDown)).height).toBeGreaterThanOrEqual(44 - Snap);
  expect(await cssOf(chosen, 'border-top-color')).not.toBe(await cssOf(other, 'border-top-color'));
  expect(await cssOf(chosen, 'background-color')).not.toBe(await cssOf(other, 'background-color'));
  const [label, code] = [chosen.locator('[data-tile-label]'), chosen.locator('[data-tile-code]')];
  expect(parseFloat(await cssOf(code, 'font-size'))).toBeLessThan(parseFloat(await cssOf(label, 'font-size')));
  expect(await cssOf(code, 'color')).not.toBe(await cssOf(label, 'color'));
  const { height } = await boxOf(chosen);
  await label.evaluate((element) => (element.textContent = 'a very long size name '.repeat(4)));
  expect((await boxOf(chosen)).height, 'the label wraps').toBeGreaterThan(height);
  expect(await isWhole(label)).toBe(true);

  const tiles = await harness(
    page,
    'ToggleTileGrid',
    {
      options: [
        { value: 'on', label: 'on' },
        { value: 'busy', label: 'busy' },
        { value: 'stopped', label: 'stopped', isDisabled: true },
      ],
      modelValue: ['on'],
      pendingValues: ['busy'],
    },
    360,
  );
  const opacityOf = (value: string) => cssOf(tiles.locator(`[data-tile="${value}"]`), 'opacity');
  expect([await opacityOf('on'), await opacityOf('busy')], 'a busy tile keeps its colour').toEqual(['1', '1']);
  expect(Number(await opacityOf('stopped'))).toBeLessThan(1);
  const [on, busy] = [await boxOf(tiles.locator('[data-tile="on"]')), await boxOf(tiles.locator('[data-tile="busy"]'))];
  expect(busy.y, 'two columns').toBe(on.y);
});

/** The pages whose cards are measured, each with a part that stands inside every card to be read. */
const CardPages = {
  access: ['/access', 'main h2'],
  media: ['/settings/media', '[data-tile]'],
  subscribers: ['/subscribers', 'main h2'],
  'source settings': [`${Afisha}/settings`, 'main h2'],
  'source pipelines': [`${Afisha}/pipelines`, 'main h2'],
  'Instagram pipelines': [`${source('202')}/pipelines`, 'main h2'],
  subject: [`/subjects/${id('900')}`, 'main h2'],
  pipeline: [`${Pipeline}/overview`, 'main h2'],
  'pipeline discoveries': [`${Pipeline}/discoveries`, 'main h2'],
} as const;

for (const [name, [path, inside]] of Object.entries(CardPages))
  test(`cards of ${name}: the one 24px padding step, on a desktop and on a phone`, async ({ browser }) => {
    for (const width of [1440, PhoneWidth]) {
      const page = await open(browser, path, width);
      await page.locator(inside).first().waitFor();
      const paddings = await page.locator(inside).evaluateAll((targets) =>
        targets.map((target) => {
          let card = target.parentElement!;
          const isCard = (box: Element) => {
            const style = getComputedStyle(box);
            return style.borderTopWidth === '1px' && parseFloat(style.borderTopLeftRadius) >= 12;
          };
          while (!isCard(card)) card = card.parentElement!;
          const style = getComputedStyle(card);
          return [style.paddingTop, style.paddingRight, style.paddingBottom, style.paddingLeft].join(' ');
        }),
      );
      expect([...new Set(paddings)], `at ${width}px`).toEqual(['24px 24px 24px 24px']);
      await page.context().close();
    }
  });

test('overview: Attention a 22rem column beside the rest on a desktop, first on a phone', async ({ browser }) => {
  const desktop = await open(browser, source('203'), 1440);
  const panel = (page: Page) => page.locator('[data-overview-panel="attention"]');
  const rest = (page: Page) => page.locator('[data-overview-main]');
  const [side, main] = [await boxOf(panel(desktop)), await boxOf(rest(desktop))];
  expect(Math.round(side.width)).toBe(352);
  expect(side.x).toBeGreaterThan(main.x + main.width);
  expect(side.y).toBe(main.y);
  expect(side.x - main.x - main.width, 'the gap between the columns').toBe(32);

  const phone = await open(browser, source('203'), PhoneWidth);
  const [first, below] = [await boxOf(panel(phone)), await boxOf(rest(phone))];
  expect(below.y - first.y - first.height, 'a phone’s smaller gap').toBe(12);
  expect((await boxOf(phone.getByRole('heading', { name: 'Attention' }))).width).toBeGreaterThan(40);
  const link = phone.locator('[data-attention] a').first();
  expect((await link.evaluate(reachDown)).height, 'an attention link under a finger').toBeGreaterThanOrEqual(44 - Snap);
});

test('settings, subject and pipeline: their 22rem side columns, and what a narrower page does with them', async ({
  browser,
}) => {
  const settings = await open(browser, `${Afisha}/settings`, 1440);
  const aside = settings.locator('[data-settings-grid] > aside');
  const sections = settings.locator('[data-settings-grid] > :not(aside)').first();
  expect(Math.round((await boxOf(aside)).width)).toBe(352);
  expect((await boxOf(aside)).x).toBeGreaterThan((await boxOf(sections)).x + (await boxOf(sections)).width);
  await settings.setViewportSize({ width: 1280, height: 900 });
  await settle(settings, false);
  const [reading, publisher] = [
    await boxOf(aside.locator(':scope > *').nth(0)),
    await boxOf(aside.locator(':scope > *').nth(1)),
  ];
  expect(publisher.y, 'Reading and Publisher side by side').toBe(reading.y);

  for (const [path, name] of [
    [`/subjects/${id('900')}`, 'Subject facts'],
    [`${Pipeline}/stages/postContentProcessing/overview`, 'Stage'],
  ] as const) {
    const desktop = await open(browser, path, 1440);
    const facts = desktop.locator(`aside[aria-label="${name}"]`);
    const main = desktop.locator(`aside[aria-label="${name}"] + *`);
    const [side, rest] = [await boxOf(facts), await boxOf(main)];
    expect(Math.round(side.width), path).toBe(352);
    expect(side.x).toBeGreaterThan(rest.x + rest.width);
    await desktop.setViewportSize({ width: PhoneWidth, height: Phone[1] });
    await settle(desktop, false);
    const [first, below] = [await boxOf(facts), await boxOf(main)];
    expect(first.y + first.height, `${path} on a phone`).toBeLessThanOrEqual(below.y);
    await desktop.context().close();
  }

  const pipeline = await open(browser, `${Pipeline}/overview`, 1440);
  const stages = pipeline.locator('section[aria-label="Section pipelines"] > *');
  await expect(stages).toHaveCount(3);
  const tops = await stages.evaluateAll((all) => all.map((card) => card.getBoundingClientRect().top));
  expect(new Set(tops).size, 'three stage cards in a row').toBe(1);
});

test('words for a screen reader alone take no room beside what is drawn', async ({ browser }) => {
  const header = await open(browser, Afisha, PhoneWidth);
  const state = header.locator('[data-source-state]').getByText('Website ·', { exact: true });
  expect((await boxOf(state)).width).toBeLessThanOrEqual(1);

  const pipelines = await open(browser, '/pipelines', PhoneWidth);
  const stage = pipelines.locator('[data-run-stage]').first();
  expect((await boxOf(stage.getByText(/^Post /))).width).toBeLessThanOrEqual(1);
  expect((await boxOf(stage.locator('[aria-hidden="true"]'))).width).toBeGreaterThan(10);
  // The next and the last run stay on a phone's table.
  await expect(pipelines.getByRole('columnheader', { name: 'Last run' })).toBeVisible();
});

test('source tabs: a narrow strip scrolls inside itself with no bar, in smaller words on a phone', async ({
  browser,
}) => {
  const page = await open(browser, Afisha, 320);
  const strip = page.getByRole('tablist').first();
  const tab = strip.getByRole('tab').first();
  expect(await isWhole(strip), 'the strip scrolls').toBe(false);
  expect(await cssOf(strip, 'overflow-x')).toBe('auto');
  expect(await cssOf(strip, 'overflow-y')).toBe('hidden');
  expect(await cssOf(strip, 'scrollbar-width')).toBe('none');
  const phoneSize = parseFloat(await cssOf(tab, 'font-size'));
  await page.setViewportSize({ width: 1440, height: 900 });
  await expect.poll(async () => parseFloat(await cssOf(tab, 'font-size'))).toBeGreaterThan(phoneSize);
});

test('new posts strip: a finger reaches it 44px high, and its drawn box stays as it is', async ({ browser }) => {
  // The strip on a source's card, and the taller one in the source page's header.
  for (const [path, drawn] of [
    ['/sources', 28],
    [Afisha, 40],
  ] as const) {
    const page = await open(browser, path, PhoneWidth);
    const strip = page.getByRole('slider').first();
    expect((await boxOf(strip)).height, path).toBe(drawn);
    expect((await strip.evaluate(reachDown)).height, path).toBeGreaterThanOrEqual(44 - Snap);
    await page.context().close();
  }
});

test('source header: the initial reads on its rounded tile, in light and in dark', async ({ browser }) => {
  for (const scheme of ['light', 'dark'] as const) {
    const page = await open(browser, Afisha, 1440, scheme);
    const tile = page.locator('[data-source-avatar]').first();
    await expect(tile).toHaveText('A');
    expect(parseFloat(await cssOf(tile, 'border-top-left-radius')), scheme).toBeGreaterThanOrEqual(12);
    const contrast = await tile.evaluate((element) => {
      const context = document.createElement('canvas').getContext('2d', { willReadFrequently: true })!;
      const style = getComputedStyle(element);
      // Each paint lies over the one before, as the tile's fill, its tint and then the letter do.
      const paint = (color: string) => {
        context.fillStyle = color;
        context.fillRect(0, 0, 1, 1);
        const [red, green, blue] = [...context.getImageData(0, 0, 1, 1).data].map((byte) => {
          const part = byte / 255;
          return part <= 0.04045 ? part / 12.92 : ((part + 0.055) / 1.055) ** 2.4;
        });
        return 0.2126 * red! + 0.7152 * green! + 0.0722 * blue!;
      };
      let fill = paint(style.backgroundColor);
      const tint = style.backgroundImage.match(/(?:rgba?|oklab|oklch|color)\([^()]*\)/)?.[0];
      if (tint) fill = paint(tint);
      const letter = paint(style.color);
      return (Math.max(fill, letter) + 0.05) / (Math.min(fill, letter) + 0.05);
    });
    expect(contrast, scheme).toBeGreaterThanOrEqual(4.5);
    await page.context().close();
  }
});

test('processed post page: whole photos, a wrapping title, a set-apart quote, a header without a photo', async ({
  browser,
}) => {
  const page = await open(browser, `${Afisha}/processed/${id('052')}`, PhoneWidth);
  const header = page.locator('[aria-label="Post header"] header');
  const photo = header.locator('img').first();
  await photo.waitFor();
  for (const image of await header.locator('img').all()) expect(await cssOf(image, 'object-fit')).toBe('contain');
  // No wide blur lies over the photo; a pill's own is as small as the pill.
  const blurred = await header.evaluate((element) => {
    const area = (box: Element) => box.getBoundingClientRect().width * box.getBoundingClientRect().height;
    return [...element.querySelectorAll('*')].filter(
      (part) => getComputedStyle(part).backdropFilter !== 'none' && area(part) > area(element) / 4,
    ).length;
  });
  expect(blurred).toBe(0);
  const title = page.locator('header[data-post-title] h1');
  expect(parseFloat(await cssOf(title, 'font-size'))).toBeGreaterThanOrEqual(24);
  await title.evaluate((element) => (element.textContent = 'word'.repeat(40)));
  expect(await isWhole(title)).toBe(true);
  expect((await boxOf(title)).x + (await boxOf(title)).width, 'the title wraps on screen').toBeLessThanOrEqual(
    PhoneWidth,
  );
  const quote = page.locator('blockquote[data-evidence]').first();
  expect(await cssOf(quote, 'font-style')).toBe('italic');
  expect(parseFloat(await cssOf(quote, 'border-inline-start-width'))).toBeGreaterThan(0);

  await page.goto(`${Afisha}/processed/${id('056')}`);
  await expect(header.locator('img')).toHaveCount(0);
  expect((await boxOf(header)).height).toBeGreaterThanOrEqual(128);

  await page.goto(`${Afisha}/posts/${id('050')}`);
  const previews = page.locator('main button img');
  await previews.first().waitFor();
  for (const image of await previews.all()) expect(await cssOf(image, 'object-fit')).toBe('contain');
});

test('processed cards: every pill 24px high in one type size, and a long date line wraps', async ({ browser }) => {
  const page = await open(browser, `${Afisha}/processed`, PhoneWidth);
  const pills = page.locator('article [data-variant]:not(svg)');
  await pills.first().waitFor();
  const sizes = await pills.evaluateAll((all) =>
    all.map((pill) => `${pill.getBoundingClientRect().height} ${getComputedStyle(pill).fontSize}`),
  );
  expect(new Set(sizes).size, sizes.join(', ')).toBe(1);
  expect(sizes[0]!.split(' ')[0]).toBe('24');
  const line = page.locator('[data-line="dates"]').first();
  const words = line.locator('span[title]').first();
  const { height } = await boxOf(line);
  await words.evaluate((element) => (element.textContent = '21 November and every day after it '.repeat(3)));
  expect((await boxOf(line)).height, 'the dates wrap').toBeGreaterThan(height);
  expect(await isWhole(line)).toBe(true);
});

test('filter bar: its count shortens to n / m by the bar’s own width', async ({ browser }) => {
  for (const tab of ['posts', 'processed']) {
    const page = await open(browser, `${Afisha}/${tab}`, 1440);
    const count = page.locator('[data-filter-summary-count]');
    const long = count.getByText(/^\d+ of \d+$/);
    const short = count.getByText(/^\d+ \/ \d+$/);
    await expect(long).toBeVisible();
    await expect(short).toBeHidden();
    await page.locator('[data-source-filter-bar]').evaluate((bar) => (bar.parentElement!.style.width = '290px'));
    await expect(short).toBeVisible();
    await expect(long).toBeHidden();
    await page.context().close();
  }
});

test('narrow screens: every state filter stays on screen, a long collection name inside its card', async ({
  browser,
}) => {
  const sources = await open(browser, '/sources', 320);
  const states = sources.locator('[aria-label="Filter by state"]');
  await expect(states.getByRole('button')).toHaveCount(6);
  const strip = await boxOf(states);
  expect(strip.x).toBeGreaterThanOrEqual(0);
  expect(strip.x + strip.width).toBeLessThanOrEqual(320);
  expect(strip.width, 'the states take a row of their own').toBeGreaterThanOrEqual(270);
  await states.getByRole('button').last().scrollIntoViewIfNeeded();
  const last = await boxOf(states.getByRole('button').last());
  expect(last.x + last.width, 'the last state scrolls into the strip').toBeLessThanOrEqual(strip.x + strip.width + 1);

  const home = await open(browser, '/', 320);
  const row = home.getByRole('list', { name: 'Latest collections' }).getByRole('listitem').first();
  const name = row.locator('a span');
  const { height } = await boxOf(name);
  await name.evaluate((element) => (element.textContent = 'A very long name of a source and its section '.repeat(3)));
  const box = await boxOf(row);
  expect(box.x + box.width).toBeLessThanOrEqual(320);
  expect((await boxOf(name)).height, 'the name trims to one line').toBe(height);
});

test('post page: the links drop under a title narrower than 16rem, and the pills wrap whole', async ({ browser }) => {
  const path = `${Afisha}/posts/${id('050')}`;
  const desktop = await open(browser, path, 1440);
  const header = (page: Page) => page.locator('header').filter({ has: page.locator('h1') });
  const original = (page: Page) => header(page).getByRole('link', { name: /original/i });
  const [outer, link] = [await boxOf(header(desktop)), await boxOf(original(desktop))];
  expect(outer.x + outer.width - link.x - link.width, 'top right').toBeLessThanOrEqual(1);
  expect(link.y - outer.y).toBeLessThanOrEqual(1);

  // A header with no room for the title's 16rem and the links drops them under it, not beside.
  const tablet = await open(browser, path, 700);
  const narrow = await boxOf(header(tablet).locator('h1'));
  expect(narrow.width).toBeGreaterThanOrEqual(256);
  expect((await boxOf(original(tablet))).y).toBeGreaterThanOrEqual(narrow.y + narrow.height);

  const phone = await open(browser, path, 320);
  const title = header(phone).locator('h1');
  await title.evaluate((element) => (element.textContent = 'Aheadlinewithnospaces'.repeat(5)));
  expect(await isWhole(title)).toBe(true);
  expect((await boxOf(title)).x + (await boxOf(title)).width).toBeLessThanOrEqual(320);
  const labels = header(phone).locator('[data-variant] [data-pill-label]');
  for (const label of (await labels.all()).slice(0, 2))
    await label.evaluate((element) => (element.textContent = 'a rather long section name'));
  for (const label of await labels.all()) expect(await isWhole(label), await label.innerText()).toBe(true);
});

test('post cards: the pills over a photo keep to one line', async ({ browser }) => {
  const page = await open(browser, `${Afisha}/posts`, 1440);
  const rows = page.locator('[data-card-top-pills]');
  await rows.first().waitFor();
  // Long names overflow the row, so a row that wraps shows it.
  for (const label of await rows.locator('[data-pill-label]').all())
    await label.evaluate((element) => (element.textContent = 'a rather long section name'));
  const lines = await rows.evaluateAll((all) =>
    all.map((row) => ({
      pills: row.children.length,
      tops: new Set([...row.children].map((pill) => pill.getBoundingClientRect().top)).size,
    })),
  );
  expect(Math.max(...lines.map((line) => line.pills)), 'a card with two pills or more').toBeGreaterThan(1);
  expect(Math.max(...lines.map((line) => line.tops))).toBe(1);
});

/** The least contrast words of this size may have (WCAG 1.4.3). */
const LeastContrast = 4.5;

/** Checks that the words of every shown match read on what is drawn behind them. */
async function expectReadable(targets: Locator, scheme: string) {
  await targets.first().waitFor();
  const shown = [];
  for (const target of await targets.all()) if (await target.isVisible()) shown.push(target);
  expect(shown.length, scheme).toBeGreaterThan(0);
  for (const target of shown)
    expect(await leastContrast(target), `${scheme}: ${await target.innerText()}`).toBeGreaterThanOrEqual(LeastContrast);
}

test('cards without a photo: the title reads on its pale tile, in light and in dark', async ({ browser }) => {
  for (const scheme of ['light', 'dark'] as const) {
    const posts = await open(browser, `${Afisha}/posts`, 1440, scheme);
    await expectReadable(posts.locator('[data-post-card]:has([data-media-card-fallback]) [data-post-link]'), scheme);
    await posts.context().close();
    const processed = await open(browser, `${Afisha}/processed`, 1440, scheme);
    await expectReadable(processed.locator('header:not(:has([data-post-image])) [data-processed-link]'), scheme);
    await processed.context().close();
  }
});

test('filter pills: every count reads, a zero too, in light and in dark', async ({ browser }) => {
  for (const scheme of ['light', 'dark'] as const) {
    // Wide enough for the type pills, which a narrower bar folds into a dropdown.
    const page = await open(browser, `${Afisha}/posts`, 2200, scheme);
    const pills = page.locator('[data-filter-option]');
    await expect(pills.filter({ has: page.getByText('0', { exact: true }) }).first()).toBeVisible();
    await expectReadable(pills.locator('.tabular-nums'), scheme);
    await page.context().close();
  }
});

test('runs filters: on a desktop the chips and the count keep one strip', async ({ browser }) => {
  const page = await open(browser, `${Afisha}/runs`, 1440);
  const bar = page.locator('[data-source-filter-bar]');
  await bar.getByRole('group', { name: 'Filter runs' }).waitFor();
  // Too narrow for both side by side at their full width: the chips give way, the count stays beside them.
  await bar.evaluate((element) => (element.parentElement!.style.width = '420px'));
  const [first, last] = await bar.evaluate((element) => {
    const parts = [...element.firstElementChild!.children].map((part) => part.getBoundingClientRect());
    return [parts[0]!, parts.at(-1)!].map(({ top, bottom }) => ({ top, bottom }));
  });
  expect(last!.top).toBeLessThan(first!.bottom);
});

test('stage schedule: on the narrowest phone the title stops short of the close button', async ({ browser }) => {
  const page = await open(browser, `${Pipeline}/overview`, 320);
  await page
    .getByRole('button', { name: /^Schedule for/ })
    .first()
    .click();
  const dialog = page.getByRole('dialog');
  const title = dialog.getByRole('heading').first();
  await title.evaluate((element) => (element.textContent = 'Post Follow Up Capture of every section schedule'));
  const textRight = await title.evaluate((element) => {
    const range = document.createRange();
    range.selectNodeContents(element);
    return Math.max(...[...range.getClientRects()].map((rect) => rect.right));
  });
  const close = await boxOf(dialog.getByRole('button', { name: /close/i }));
  expect(textRight).toBeLessThanOrEqual(close.x + 1);
  expect(await isWhole(dialog), 'nothing runs sideways').toBe(true);
});

test('pipeline discoveries: the table fills its card, its words from the left', async ({ browser }) => {
  // The demo's one section with discoveries.
  const page = await open(browser, `/pipelines/${id('007')}/discoveries`, 1440);
  const table = page.getByRole('table').first();
  await table.waitFor();
  const { filled, align } = await table.evaluate((element) => ({
    filled: element.getBoundingClientRect().width - element.parentElement!.clientWidth,
    align: getComputedStyle(element.querySelector('th')!).textAlign,
  }));
  expect(Math.abs(filled)).toBeLessThanOrEqual(1);
  expect(align).toBe('left');
});

test('listing facts: a long amount and place trim in their pills, the icons keep their size', async ({ browser }) => {
  const page = await open(browser, '/access', PhoneWidth);
  const price = await harness(
    page,
    'ListingCardFacts',
    {
      variant: 'outline',
      processed: true,
      onImage: true,
      listing: {
        price: { amount: 123456789012345, currency: 'UZS' },
        periodType: 'month',
        rooms: 2,
        district: 'Мирзо-Улугбекский район',
        city: 'Ташкент шахри',
      },
    },
    150,
  );
  const outer = await boxOf(price);
  const amount = price.locator('[data-listing-price]');
  const pill = await boxOf(amount);
  expect(pill.height, 'one line').toBe(24);
  expect(pill.x + pill.width).toBeLessThanOrEqual(outer.x + outer.width + 0.5);
  expect(await isWhole(amount.getByText(/^123/))).toBe(false);
  expect(
    (await boxOf(amount.locator('[data-pill-row] > span').first())).width,
    'the currency’s name',
  ).toBeLessThanOrEqual(1);
  expect((await boxOf(amount.locator('[data-pill-leading] svg'))).width).toBeGreaterThanOrEqual(10);

  const places = price.locator('[data-listing-place]');
  const [district, city] = [await boxOf(places.nth(0)), await boxOf(places.nth(1))];
  expect(city.y, 'the two places share a row').toBe(district.y);
  expect(district.x + district.width).toBeLessThanOrEqual(city.x);
  expect(city.x + city.width).toBeLessThanOrEqual(outer.x + outer.width + 0.5);
  expect(await isWhole(places.nth(0).locator('[data-pill-label]')), 'the district trims').toBe(false);
  expect((await boxOf(places.nth(0).locator('svg'))).width).toBeGreaterThanOrEqual(10);
  for (const list of ['Place', 'Property facts'])
    expect((await boxOf(price.getByRole('list', { name: list }))).height, `${list} row`).toBe(24);
});
