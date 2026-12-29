import { expect, type Browser, type Page } from '@playwright/test';
import { openTab, Phone, sizeOf, test, type Size } from './OpenTab';
import { settle } from './Settle';

/** The pipeline canvas over the demo: its lanes, a run moving through them, its runs, keys, details and gate. */

const Pipeline = '/pipelines/00000000-0000-4000-8000-000000000008';
const PreviewSteps = ['fetch:1', 'parse-response:1', 'paginate:1', 'save-discoveries:1'];

/** The finished run the demo keeps beside the one at work: 97 processed, 13 unchanged, 8 failed. */
const EarlierRun = '00000000-0000-4000-8002-000000000001';

const nodeOf = (page: Page, id: string) => page.locator(`[data-flow-node="${id}"]`);
const preview = (step: string) => `postPreviewCapture:${step}`;
const laneOf = (page: Page, stage: string) => page.locator(`[data-flow-lane="${stage}"]`);
const processing = (page: Page) => laneOf(page, 'postContentProcessing').locator('[data-flow-lane-head]');
const currentTab = (page: Page) => page.locator('nav[aria-label="Pipeline views"] [aria-current="page"]');
const gate = (page: Page) => page.locator('[data-orientation-gate]');

/** Opens `path` at this size under a finger, or in a window under a mouse, with motion on and time passing. */
async function open(browser: Browser, path: string, size: Size, hasTouch = true) {
  const page = await openTab(browser, size, { hasTouch, isLive: true, reducedMotion: 'no-preference' });
  await page.goto(path);
  return page;
}

/** A small phone on its side, less Safari's bar. */
const SmallLandscape: Size = [667, 325];

test('canvas: a lane per stage in order, a queue where the server counts one, a plain hand-over elsewhere', async ({
  page,
}) => {
  await page.goto(Pipeline);
  await expect(currentTab(page)).toHaveText('Canvas');
  await expect(page.locator('[data-flow-lane]')).toHaveCount(3);
  await expect(page.locator('[data-flow-lane]').first()).toHaveAttribute('aria-label', 'Post Preview Capture');
  await expect(page.locator('[data-kind="store"]')).toHaveCount(1);
  await expect(nodeOf(page, 'postFollowUpCapture:queue')).toContainText('queued');
});

test('canvas: Run now moves the lane through every step, and nothing on the page moves with it', async ({ page }) => {
  await page.goto(`${Pipeline}/stages/postPreviewCapture`);
  await nodeOf(page, preview('trigger')).click();
  await page.getByRole('button', { name: 'Run post preview capture now' }).click();
  const stateOf = (step: string) => nodeOf(page, preview(step)).getAttribute('data-state');
  await expect.poll(() => stateOf('save-discoveries:1'), { timeout: 10_000 }).toBe('pending');
  const placeOf = () => page.locator('[data-pipeline-canvas]').boundingBox();
  const before = await placeOf();
  const seen = new Set<string>();
  await expect
    .poll(
      async () => {
        for (const step of PreviewSteps) if ((await stateOf(step)) === 'running') seen.add(step);
        return seen.size;
      },
      { timeout: 30_000, intervals: [150] },
    )
    .toBe(PreviewSteps.length);
  await expect(page.locator('[data-flow-lane-head]')).toContainText('completed', { timeout: 20_000 });
  for (const step of PreviewSteps) await expect(nodeOf(page, preview(step))).toHaveAttribute('data-state', 'completed');
  expect(await placeOf()).toEqual(before);
});

test('canvas: arrows, Enter and Escape reach a step, open it and close it', async ({ page }) => {
  await page.goto(Pipeline);
  await nodeOf(page, preview('trigger')).focus();
  await page.keyboard.press('ArrowRight');
  await expect(nodeOf(page, preview('fetch:1'))).toBeFocused();
  await page.keyboard.press('Enter');
  const details = page.locator('[data-canvas-details]');
  await expect(details.getByRole('heading', { name: 'Fetch source' })).toBeVisible();
  await expect(details.locator('dl')).toContainText('Completed2');
  await page.keyboard.press('Escape');
  await expect(details).toHaveCount(0);
  await expect(nodeOf(page, preview('fetch:1'))).toBeFocused();
});

test('canvas: a stage shows its whole run, and one attempt once it is chosen', async ({ page }) => {
  await page.goto(`${Pipeline}/stages/postPreviewCapture`);
  const attempts = page.getByRole('combobox', { name: 'Attempt' });
  await expect(attempts).toHaveText('Whole run');
  await nodeOf(page, preview('fetch:1')).click();
  const details = page.locator('[data-canvas-details]');
  await expect(details.locator('dl')).toContainText('Completed2');
  await attempts.click();
  await page.getByRole('option').nth(2).click();
  await expect(details).toContainText('HTTP 200');
  await expect(details.getByRole('heading', { name: 'Fetch source' })).toBeVisible();
});

test('canvas: an earlier run opens from its lane without moving the view, and Back returns to the latest', async ({
  page,
}) => {
  await page.goto(Pipeline);
  await expect(processing(page)).toContainText('running');
  const step = nodeOf(page, 'postContentProcessing:process-capture:1');
  await step.click();
  await page.getByRole('button', { name: 'Zoom in' }).click();
  const plane = page.locator('[data-canvas-plane]');
  // The open step moves into sight in the next frame, and only then the view stands still.
  await page.waitForTimeout(500);
  const view = await plane.getAttribute('style');
  await processing(page).locator('[data-run-picker]').click();
  await page.locator(`[data-run-choice="${EarlierRun}"]`).click();
  await expect(page).toHaveURL(new RegExp(`\\?run=${EarlierRun}$`));
  await expect(processing(page)).toContainText('partial');
  await expect(step).toHaveAttribute('aria-pressed', 'true');
  expect(await plane.getAttribute('style')).toBe(view);
  await page.goBack();
  await expect(processing(page)).toContainText('running');
  await expect(step).toHaveAttribute('aria-pressed', 'true');
  expect(await plane.getAttribute('style')).toBe(view);
});

test('canvas: a view moved off the open step stays there while the run goes on', async ({ page }) => {
  await page.goto(Pipeline);
  const step = nodeOf(page, 'postContentProcessing:process-capture:1');
  await step.click();
  await page.waitForTimeout(500);
  await page.locator('[aria-roledescription]').focus();
  for (let press = 0; press < 3; press += 1) await page.keyboard.press('Shift+ArrowUp');
  const plane = page.locator('[data-canvas-plane]');
  const view = await plane.getAttribute('style');
  const figures = await step.getAttribute('aria-label');
  await expect.poll(() => step.getAttribute('aria-label'), { timeout: 20_000 }).not.toBe(figures);
  await expect(step).toHaveAttribute('aria-pressed', 'true');
  expect(await plane.getAttribute('style')).toBe(view);
});

test('canvas: a link opens an earlier run, and says how many of its items failed', async ({ page }) => {
  await page.goto(`${Pipeline}/canvas?run=${EarlierRun}`);
  await expect(processing(page)).toContainText('partial');
  const step = nodeOf(page, 'postContentProcessing:deserialize-capture:1');
  await expect(step).toHaveAttribute('data-state', 'completed');
  await expect(step).toContainText('8 failed');
  await processing(page).getByRole('link').click();
  await expect(page).toHaveURL(new RegExp(`/stages/postContentProcessing/canvas\\?run=${EarlierRun}$`));
  const picker = page.getByRole('combobox', { name: 'Run', exact: true });
  await picker.press('Enter');
  const latest = page.getByRole('option', { name: 'Follow the latest run' });
  // The list takes keys a moment after it is drawn.
  await expect(async () => {
    await page.keyboard.press('Home');
    await expect(latest).toHaveAttribute('data-active', '', { timeout: 250 });
  }).toPass();
  await page.keyboard.press('Enter');
  await expect(processing(page)).toContainText('running');
  await expect(picker).toBeFocused();
});

test('canvas: Stop asks first, then ends the run and leaves the focus in its lane', async ({ page }) => {
  await page.goto(Pipeline);
  const stop = page.getByRole('button', { name: 'Stop the run of Post Content Processing' });
  // By keys: Safari gives a clicked button no focus to come back to.
  await stop.focus();
  await page.keyboard.press('Enter');
  const question = page.getByRole('alertdialog');
  await question.getByRole('button', { name: 'Keep running' }).click();
  await expect(stop).toBeFocused();
  await expect(processing(page)).toContainText('running');
  await page.keyboard.press('Enter');
  await question.getByRole('button', { name: 'Stop', exact: true }).click();
  await expect(processing(page)).toContainText('cancelled');
  await expect(stop).toHaveCount(0);
  await expect(processing(page).locator(':focus')).toHaveCount(1);
});

/** Whether nothing hides the canvas's focused control: no edge, no zoom button, no bar of the page. */
const isFocusSeen = (page: Page) =>
  page.evaluate(() => {
    const focused = document.activeElement!;
    // WebKit's Tab passes over links, so it leaves the canvas sooner.
    if (!focused.closest('[aria-roledescription] *')) return true;
    const { left, width, top, bottom } = focused.getBoundingClientRect();
    return [top + 2, bottom - 2].every((y) => focused.contains(document.elementFromPoint(left + width / 2, y)));
  });

for (const reducedMotion of ['no-preference', 'reduce'] as const)
  test(`canvas: on a small phone Tab and the arrows never leave the focus out of sight, motion ${reducedMotion}`, async ({
    browser,
  }) => {
    const page = await openTab(browser, SmallLandscape, { isLive: true, reducedMotion });
    // A press while the page still loads can be scrolled away by what comes in above.
    await page.goto(`${Pipeline}/canvas`, { waitUntil: 'networkidle' });
    await nodeOf(page, preview('trigger')).focus();
    for (const key of [...Array<string>(6).fill('ArrowRight'), 'ArrowDown', 'ArrowUp', 'ArrowRight', 'ArrowUp']) {
      await page.keyboard.press(key);
      await expect.poll(() => isFocusSeen(page), { message: `after ${key}`, timeout: 2_000 }).toBe(true);
    }
    await page.locator('[aria-roledescription]').focus();
    for (let stop = 1; stop <= 11; stop += 1) {
      await page.keyboard.press('Tab');
      await expect.poll(() => isFocusSeen(page), { message: `at stop ${stop}`, timeout: 2_000 }).toBe(true);
    }
  });

test('canvas: on a small phone the last step can be read beside the zoom buttons', async ({ browser }) => {
  const page = await open(browser, `${Pipeline}/canvas`, SmallLandscape);
  await expect(page.locator('[data-flow-lane]')).toHaveCount(3);
  // The plane at its lower end, where nothing can move the last lane any higher.
  await page.locator('[aria-roledescription]').focus();
  for (let step = 0; step < 4; step += 1) await page.keyboard.press('Shift+ArrowDown');
  const gap = await page.evaluate(() => {
    const boxes = (selector: string) =>
      [...document.querySelectorAll(selector)].map((el) => el.getBoundingClientRect());
    const [buttons] = boxes('[aria-roledescription] > [role="group"]');
    const texts = boxes('[data-flow-lane="postContentProcessing"] [data-flow-node]');
    // A step that has its figures is the highest, and the last one gets them when it ends.
    return buttons!.top - Math.max(...texts.map((text) => text.bottom));
  });
  expect(gap).toBeGreaterThanOrEqual(0);
});

test('canvas: the details of a queue lead to its discoveries, and back returns to the canvas', async ({ page }) => {
  await page.goto(Pipeline);
  await nodeOf(page, 'postFollowUpCapture:queue').click();
  await page.getByRole('link', { name: 'Open discoveries' }).click();
  await expect(currentTab(page)).toHaveText('Discoveries');
  await page.goBack();
  await expect(currentTab(page)).toHaveText('Canvas');
});

test('canvas: a phone starts on Overview, and is asked to turn only for the canvas', async ({ browser }) => {
  const first = await open(browser, Pipeline, Phone);
  await expect(currentTab(first)).toHaveText('Overview');
  const upright = await open(browser, `${Pipeline}/canvas`, Phone);
  await expect(gate(upright)).toBeVisible();
  await expect(upright.locator('[data-pipeline-canvas]')).toBeHidden();
  await upright.getByRole('link', { name: 'Open the overview instead' }).click();
  await expect(currentTab(upright)).toHaveText('Overview');
  await expect(gate(upright)).toHaveCount(0);
});

/** The parts of the gate that a bar of the page hides, without a scroll by the reader. */
const hiddenOfGate = (page: Page) =>
  gate(page).evaluate((element) => {
    // The page scrolls inside `main`, which fills the room between the two bars.
    const { top, bottom } = element.closest('main')!.getBoundingClientRect();
    return [...element.querySelectorAll('svg, h2, p, a, button')]
      .filter((part) => part.getBoundingClientRect().top < top || part.getBoundingClientRect().bottom > bottom)
      .map((part) => part.textContent?.trim() || part.tagName);
  });

/** Takes the demo's banner away, which a console over a real host never shows. */
const NoBanner = `(() => {
  const sheet = new CSSStyleSheet();
  sheet.replaceSync('main div:has(> aside) { display: none }');
  document.adoptedStyleSheets = [...document.adoptedStyleSheets, sheet];
})();`;

for (const language of ['en', 'ru', 'uz'])
  test(`canvas: a phone shows the whole gate between its bars, in ${language}`, async ({ browser }) => {
    for (const width of [320, 375, 402])
      for (const scripts of [[], [NoBanner]]) {
        const page = await openTab(browser, sizeOf(width), { kept: { 'scfd.language': language }, scripts });
        await page.goto(`${Pipeline}/canvas`);
        await gate(page).waitFor();
        await settle(page, false);
        const place = `${width}px, ${scripts.length ? 'no banner' : 'the demo'}`;
        expect(await hiddenOfGate(page), place).toEqual([]);
        // The same by a press on the view's tab: the router puts the page at its top first.
        const tabs = page.locator('main nav a');
        await tabs.nth(1).click();
        await expect(gate(page)).toHaveCount(0);
        await tabs.first().click();
        await gate(page).waitFor();
        await settle(page, false);
        expect(await hiddenOfGate(page), `${place}, by its tab`).toEqual([]);
        await page.context().close();
      }
  });

for (const [name, size, hasTouch] of [
  ['a phone on its side', [844, 340], true],
  ['a narrow desktop window', [390, 844], false],
  ['an upright tablet', [820, 1180], true],
] as const) {
  test(`canvas: ${name} passes the gate`, async ({ browser }) => {
    const page = await open(browser, `${Pipeline}/canvas`, size, hasTouch);
    await expect(page.locator('[data-flow-lane]').first()).toBeAttached();
    await expect(page.locator('[data-pipeline-canvas]')).toBeVisible();
    await expect(gate(page)).toHaveCount(0);
  });
}
