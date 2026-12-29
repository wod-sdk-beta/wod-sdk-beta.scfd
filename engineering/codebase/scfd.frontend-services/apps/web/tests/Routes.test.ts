import { flushPromises, mount } from '@vue/test-utils';
import { RouterHistoryMode } from '@wod-sdk-beta/fe/router';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import AppRoot from '../src/bootstrap/AppRoot.vue';
import { useGalleryView } from '../src/application/preferences/UseGalleryView';
import { createWebRouter } from '../src/bootstrap/router/Routes';
import { spokenText } from './SpokenText';

const wrappers: ReturnType<typeof mount>[] = [];

beforeEach(() => {
  vi.stubEnv('MODE', 'demo');
  vi.stubGlobal('fetch', vi.fn());
});
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
  window.localStorage.clear();
  vi.unstubAllEnvs();
  vi.unstubAllGlobals();
});

/** The demo's Afisha.uz, the one collected source. */
const Afisha = '/sources/00000000-0000-4000-8000-000000000200';
const FashionPipeline = '/pipelines/00000000-0000-4000-8000-000000000005';
/** The demo's Tashkent Fashion Week subject. */
const FashionWeek = '00000000-0000-4000-8000-000000000900';
const FashionShowTitle = 'Показ мод The Fashion Show Line 2026';
const FashionShowSummary = 'a runway show of Tashkent designers’ autumn collections';

/** Mounts the demo console at `path`, routed as in the browser but over memory history. */
async function renderAt(path: string) {
  const router = createWebRouter(RouterHistoryMode.Memory);
  await router.push(path);
  await router.isReady();
  const wrapper = mount(AppRoot, { global: { plugins: [router] }, attachTo: document.body });
  wrappers.push(wrapper);
  return { router, wrapper };
}

/** Each place: its path, its heading, its current sidebar entry, the region its panel renders, what the bar shows. */
const places = [
  ['/', 'Home', 'Home', 'Health', 'Home'],
  ['/sources', 'Content sources', 'Content sources', 'Sources', 'Content sources'],
  ['/available', 'Available', 'Available', 'Available sources', 'Available'],
  [Afisha, 'Afisha.uz', 'Afisha.uz', 'Attention', 'Website'],
  [`${Afisha}/posts`, 'Afisha.uz', 'Afisha.uz', 'Posts', 'Website'],
  [`${Afisha}/processed`, 'Afisha.uz', 'Afisha.uz', 'Filter processed posts', 'Website'],
  [`${Afisha}/runs`, 'Afisha.uz', 'Afisha.uz', 'Runs', 'Website'],
  [`${Afisha}/settings`, 'Afisha.uz', 'Afisha.uz', 'Reading', 'Website'],
  ['/pipelines', 'Pipelines', 'Pipelines', 'Pipelines', 'Pipelines'],
  [FashionPipeline, 'Fashion', 'Fashion', 'Steps of the pipeline Fashion', 'Fashion'],
  [`${FashionPipeline}/overview`, 'Fashion', 'Fashion', 'Section pipelines', 'Overview'],
  ['/subjects', 'Subjects', 'Subjects', 'Subjects', 'Subjects'],
  [`/subjects/${FashionWeek}`, 'Tashkent Fashion Week', 'Subjects', 'Subject facts', 'Subjects'],
  ['/subscribers', 'Subscribers', 'Subscribers', 'Subscribers', 'Subscribers'],
  ['/access', 'Access', 'Access', 'This session', 'Access'],
  ['/settings/media', 'Media', 'Media', 'Post image sizes', 'Media'],
] as const;

describe('console routes', () => {
  it.each(places)('renders %s in the frame with demo data', async (path, heading, entry, region, bar) => {
    const { wrapper } = await renderAt(path);
    await vi.waitFor(() => expect(wrapper.find(`[aria-label="${region}"]`).exists()).toBe(true));
    await vi.waitFor(() => expect(wrapper.get('h1').text()).toContain(heading));
    expect(wrapper.findAll('h1')).toHaveLength(1);
    expect(wrapper.get('nav[aria-label="Console"] [aria-current="page"]').text()).toContain(entry);
    expect(wrapper.get('[data-app-frame-bar]').text()).toContain(bar);
    expect(wrapper.get('[data-app-frame-brand]').text()).toContain('test');
  });

  it('titles the Sources page "Content sources" and puts one "Content Publishers" header above the publisher groups', async () => {
    const { wrapper } = await renderAt('/sources');
    await vi.waitFor(() => expect(wrapper.find('[aria-label="Sources"]').exists()).toBe(true));
    await vi.waitFor(() => expect(wrapper.get('h1').text()).toBe('Content sources'));
    await vi.waitFor(() =>
      expect(wrapper.findAll('h2').filter((heading) => heading.text() === 'Content Publishers')).toHaveLength(1),
    );
  });

  it("names a subject's crumb after the subject once its page has read it", async () => {
    const { wrapper } = await renderAt(`/subjects/${FashionWeek}`);
    await vi.waitFor(() => expect(wrapper.get('[data-app-frame-bar]').text()).toContain('Tashkent Fashion Week'));
    expect(wrapper.get('[data-app-frame-bar]').text()).not.toContain('Subject ');
  });

  it('names the operator menu in its own words and shows a source under its publisher', async () => {
    const { wrapper } = await renderAt(Afisha);
    await vi.waitFor(() => expect(wrapper.find('[aria-label="Open source"]').exists()).toBe(true));
    const menu = wrapper.get('nav[aria-label="Console"]').text();
    for (const word of [
      'Home',
      'Collect',
      'Content sources',
      'Available',
      'Pipelines',
      'Subjects',
      'Deliver',
      'Subscribers',
      'System',
      'Access',
    ])
      expect(menu).toContain(word);
    for (const word of ['Overview', 'Runs', 'Hosts', 'Posts', 'Subscriptions']) expect(menu).not.toContain(word);
    expect(wrapper.get('[aria-label="Open source"]').text()).toContain('Afisha');
    expect(wrapper.get('[aria-label="Open source"]').text()).toContain('Afisha.uz');
    expect(wrapper.get('[data-app-frame-bar]').text()).toContain('Afisha');
    expect(wrapper.find('[aria-label="Workspace"]').exists()).toBe(false);
  });

  it('shows what the AI made of a post, and links a subject post to its post page', async () => {
    const { router, wrapper } = await renderAt(`${Afisha}/processed`);
    const showCard = () =>
      wrapper.findAll('article').find((card) => {
        const link = card.find('a[data-processed-link]');
        return link.exists() && link.text() === FashionShowSummary;
      });
    await vi.waitFor(() => expect(showCard()).toBeDefined());
    const show = showCard()!;
    expect(show.get('ul[aria-label="Processed post badges"] li:first-child').text()).toBe('event');
    expect(show.get('[data-post-age="collected"]').attributes('aria-label')).toMatch(/^Collected /);
    expect(show.get('header [data-ai-brand]').attributes('data-ai-brand')).toBe('claude');
    expect(show.get('header [data-provider-pill]').attributes('aria-label')).toBe('Claude Haiku 5.5');
    expect(show.find('footer').exists()).toBe(false);
    expect(show.get('[aria-label="Event extraction"]').text()).toContain('Youth Creativity Palace');
    const href = show.get('a[data-processed-link]').attributes('href')!;
    expect(href).toMatch(new RegExp(`^${Afisha}/processed/`));

    await router.push(`/subjects/${FashionWeek}`);
    await vi.waitFor(() => expect(wrapper.find('[aria-label="Subject facts"]').exists()).toBe(true));
    const postHref = href.replace('/processed/', '/posts/');
    expect(wrapper.get(`a[href="${postHref}"]`).text()).toContain(FashionShowTitle);
  });

  it('opens a processed card on its own page, in the frame, with the trail ending in the post and its links', async () => {
    const { router, wrapper } = await renderAt(`${Afisha}/processed`);
    const showLink = () => wrapper.findAll('a[data-processed-link]').find((link) => link.text() === FashionShowSummary);
    await vi.waitFor(() => expect(showLink()).toBeDefined());
    const link = showLink()!;
    const postId = link.attributes('href')!.split('/').at(-1)!;
    await link.trigger('click');
    await vi.waitFor(() => expect(router.currentRoute.value.path).toBe(`${Afisha}/processed/${postId}`));
    expect(router.currentRoute.value.name).toBe('source-processed-post');
    await vi.waitFor(() => expect(wrapper.find('[aria-label="Processed post"] h1').exists()).toBe(true));
    expect(wrapper.findAll('h1')).toHaveLength(1);
    expect(wrapper.get('h1').text()).toBe(FashionShowTitle);
    expect(wrapper.get('nav[aria-label="Console"] [aria-current="page"]').text()).toContain('Afisha.uz');

    const bar = wrapper.get('[data-app-frame-bar]');
    await vi.waitFor(() => expect(bar.text()).toContain(FashionShowTitle));
    const trail = bar.text();
    expect(trail.indexOf('Collect')).toBeLessThan(trail.indexOf('Content sources'));
    expect(trail.indexOf('Afisha.uz')).toBeLessThan(trail.indexOf('Processed'));
    expect(trail.indexOf('Processed')).toBeLessThan(trail.indexOf(FashionShowTitle));
    expect(bar.find(`a[href="${Afisha}/processed"]`).exists()).toBe(true);

    for (const section of ['Tags', 'Event extraction', 'Processing passes', 'Links'])
      expect(wrapper.find(`section[aria-label="${section}"]`).exists()).toBe(true);
    expect(wrapper.get('[aria-label="Event extraction"] blockquote').text()).toContain('21 ноября');
    expect(wrapper.get('[aria-label="Links"] a[href$="/posts/' + postId + '"]').text()).toBe('Open post');
    expect(wrapper.get('[aria-label="Links"] a[target="_blank"]').text()).toContain('Open original');

    await wrapper.get('[aria-label="Links"] a[href$="/posts/' + postId + '"]').trigger('click');
    await vi.waitFor(() => expect(router.currentRoute.value.name).toBe('source-post'));
  });

  it('answers a processed post that is not in the source with the page’s error state', async () => {
    const { wrapper } = await renderAt(`${Afisha}/processed/00000000-0000-4000-8000-00000000ffff`);
    await vi.waitFor(() => expect(wrapper.text()).toContain('This post is not processed yet'));
    expect(wrapper.findAll('h1')).toHaveLength(0);
    expect(wrapper.get('[data-app-frame-bar]').text()).toContain('Processed');
  });

  it('opens a pipeline from the directory and links to a specific run audit', async () => {
    const { router, wrapper } = await renderAt('/pipelines');
    const pipeline = `a[href="${FashionPipeline}"]`;
    await vi.waitFor(() => expect(wrapper.find(pipeline).exists()).toBe(true));
    await wrapper.get(pipeline).trigger('click');
    await vi.waitFor(() => expect(router.currentRoute.value.path).toBe(FashionPipeline));
    const views = () => wrapper.get('nav[aria-label="Pipeline views"]');
    await vi.waitFor(() => expect(views().get('[aria-current="page"]').text()).toBe('Canvas'));
    await views().get(`a[href="${FashionPipeline}/overview"]`).trigger('click');
    await vi.waitFor(() =>
      expect(
        wrapper.find('[aria-label="Section pipelines"] a[aria-label="Open Post Content Processing pipeline"]').exists(),
      ).toBe(true),
    );
    expect(views().get('[aria-current="page"]').text()).toBe('Overview');
    await views().get(`a[href="${FashionPipeline}/discoveries"]`).trigger('click');
    await vi.waitFor(() => expect(router.currentRoute.value.path).toBe(`${FashionPipeline}/discoveries`));
    await views().get(`a[href="${FashionPipeline}/logs"]`).trigger('click');
    await vi.waitFor(() => expect(router.currentRoute.value.path).toBe(`${FashionPipeline}/logs`));
    await vi.waitFor(() => expect(wrapper.find('[aria-label="Run history"] a').exists()).toBe(true));
    const run = wrapper.get('[aria-label="Run history"] a');
    const href = run.attributes('href');
    expect(href).toMatch(new RegExp(`^${FashionPipeline}/runs/[0-9a-f-]+$`));
    await run.trigger('click');
    await vi.waitFor(() => expect(router.currentRoute.value.path).toBe(href));
    await vi.waitFor(() => expect(wrapper.get('[aria-label="Run monitor"]').text()).toContain('Selected run'));
    expect(wrapper.get('[data-app-frame-bar]').text()).toContain('Run audit');
    const sidebar = () => wrapper.get('nav[aria-label="Console"]');
    expect(sidebar().get('[aria-current="page"]').text()).toBe('Fashion');
    expect(wrapper.get(`[aria-label="Run monitor"] a[href="${FashionPipeline}/logs"]`).text()).toBe('Follow live');
    await sidebar().get('a[href="/subscribers"]').trigger('click');
    await vi.waitFor(() => expect(router.currentRoute.value.path).toBe('/subscribers'));
    expect(sidebar().get('[aria-current="page"]').attributes('href')).toBe('/subscribers');
    await sidebar().get('a[aria-label="Open Fashion pipelines"]').trigger('click');
    await vi.waitFor(() => expect(router.currentRoute.value.path).toBe(FashionPipeline));
    await views().get(`a[href="${FashionPipeline}/overview"]`).trigger('click');
    const node = '[aria-label="Section pipelines"] a[aria-label="Open Post FollowUp Capture pipeline"]';
    await vi.waitFor(() => expect(wrapper.find(node).exists()).toBe(true));
    await wrapper.get(node).trigger('click');
    await vi.waitFor(() =>
      expect(router.currentRoute.value.path).toBe(`${FashionPipeline}/stages/postFollowUpCapture`),
    );
    await views().get(`a[href="${FashionPipeline}/stages/postFollowUpCapture/overview"]`).trigger('click');
    await vi.waitFor(() =>
      expect(wrapper.find('[aria-label="Pipeline steps"] [data-operation="save-capture"]').exists()).toBe(true),
    );
    await wrapper.get('button[data-operation="save-capture"]').trigger('click');
    expect(wrapper.get('[aria-label="Step details"]').text()).toContain('Save capture');
    expect(wrapper.find('[aria-label="Section pipelines"]').exists()).toBe(false);
    await sidebar().get('a[href="/subscribers"]').trigger('click');
    await vi.waitFor(() => expect(router.currentRoute.value.path).toBe('/subscribers'));
    await sidebar().get('a[aria-label="Open Post FollowUp Capture pipeline for Fashion"]').trigger('click');
    await vi.waitFor(() =>
      expect(router.currentRoute.value.path).toBe(`${FashionPipeline}/stages/postFollowUpCapture`),
    );
  });

  it('opens a run by its address alone, and Back leaves it for the page before', async () => {
    const run = '00000000-0000-4000-8000-000000000089';
    const { router, wrapper } = await renderAt('/subscribers');
    await router.push(`/runs/${run}`);
    await vi.waitFor(() => expect(router.currentRoute.value.name).toBe('pipeline-run'));
    expect(router.currentRoute.value.path).toMatch(new RegExp(`^/pipelines/[0-9a-f-]+/runs/${run}$`));
    await vi.waitFor(() => expect(wrapper.find('[aria-label="Step totals"]').exists()).toBe(true), { timeout: 5000 });
    expect(wrapper.get('[aria-label="Run monitor"]').text()).toContain('Selected run');
    router.back();
    await vi.waitFor(() => expect(router.currentRoute.value.path).toBe('/subscribers'));
  });

  it('keeps the run history on the chosen stage from run to run', async () => {
    const pipeline = '/pipelines/00000000-0000-4000-8000-000000000008';
    const { router, wrapper } = await renderAt(`${pipeline}/logs?stage=postContentProcessing`);
    const runs = () => wrapper.findAll('[aria-label="Run history"] li a');
    const stages = () => runs().map((run) => run.get('[data-run-stage]').attributes('data-run-stage'));
    await vi.waitFor(() => expect(runs().length).toBeGreaterThan(1), { timeout: 5000 });
    for (const index of [0, 1]) {
      const [path] = runs()[index]!.attributes('href')!.split('?');
      await runs()[index]!.trigger('click');
      await vi.waitFor(() => expect(router.currentRoute.value.path).toBe(path));
      await vi.waitFor(() => expect(runs().length).toBeGreaterThan(1));
      expect(router.currentRoute.value.query).toEqual({ stage: 'postContentProcessing' });
      expect(new Set(stages())).toEqual(new Set(['postContentProcessing']));
    }
  });

  it('says that an address names no run, under Pipelines in the trail and the sidebar', async () => {
    const { router, wrapper } = await renderAt('/runs/nobody');
    await vi.waitFor(() => expect(wrapper.text()).toContain('Run not found'));
    expect(router.currentRoute.value.path).toBe('/runs/nobody');
    expect(wrapper.findAll('h1').map((heading) => heading.text())).toEqual(['Run']);
    const bar = wrapper.get('[data-app-frame-bar]');
    expect(bar.get('a[href="/pipelines"]').text()).toBe('Pipelines');
    expect(bar.text()).toContain('Run audit');
    expect(wrapper.get('nav[aria-label="Console"] [aria-current="page"]').text()).toContain('Pipelines');
  });

  it('opens the runs a canvas is linked with, and goes back to the latest', async () => {
    const pipeline = '/pipelines/00000000-0000-4000-8000-000000000008';
    const earlier = '00000000-0000-4000-8002-000000000001';
    const { router, wrapper } = await renderAt(`${pipeline}/canvas?run=${earlier}`);
    const lane = () => wrapper.get('[data-flow-lane="postContentProcessing"] [data-flow-lane-head]');
    await vi.waitFor(() => expect(lane().text()).toContain('partial'), { timeout: 5000 });
    const stage = lane().get(`a[href^="${pipeline}/stages/postContentProcessing/canvas"]`);
    expect(stage.attributes('href')).toContain(`?run=${earlier}`);

    await lane().get('[data-run-picker]').trigger('click');
    const latest = () =>
      [...document.body.querySelectorAll<HTMLElement>('[role="option"]')].find((option) =>
        option.textContent?.includes('Follow the latest run'),
      );
    await vi.waitFor(() => expect(latest()).toBeDefined());
    latest()!.click();
    await vi.waitFor(() => expect(router.currentRoute.value.fullPath).toBe(`${pipeline}/canvas`));
    await vi.waitFor(() => expect(lane().text()).not.toContain('partial'));
    router.back();
    await vi.waitFor(() => expect(router.currentRoute.value.query).toEqual({ run: earlier }));
    await vi.waitFor(() => expect(lane().text()).toContain('partial'));
  });

  it('links a run’s log to the canvas of that run', async () => {
    const pipeline = '/pipelines/00000000-0000-4000-8000-000000000008';
    const run = '00000000-0000-4000-8002-000000000001';
    const { wrapper } = await renderAt(`${pipeline}/stages/postContentProcessing/runs/${run}`);
    const canvas = `a[href="${pipeline}/stages/postContentProcessing/canvas?run=${run}"]`;
    await vi.waitFor(() => expect(wrapper.find(canvas).exists()).toBe(true), { timeout: 5000 });
    expect(wrapper.get(canvas).text()).toBe('Show on the canvas');
  });

  it('opens stage details from the source card and edits its schedule in a dialog', async () => {
    const { router, wrapper } = await renderAt(`${Afisha}/pipelines`);
    const link = 'a[aria-label="Open Post Preview Capture pipeline"]';
    await vi.waitFor(() => expect(wrapper.find(link).exists()).toBe(true));
    expect(wrapper.find('details').exists()).toBe(false);
    expect(wrapper.get(link).attributes('href')).toBe(`${FashionPipeline}/stages/postPreviewCapture`);
    await wrapper.get(link).trigger('click');
    await vi.waitFor(() => expect(router.currentRoute.value.name).toBe('pipeline-stage'));
    await vi.waitFor(() => expect(wrapper.get('h1').text()).toBe('Post Preview Capture pipeline'));
    const stageCrumb = wrapper.get('[data-app-frame-bar] [data-trail="full"] [aria-current="page"]');
    expect(stageCrumb.get('[aria-hidden="true"]').text()).toBe('PPC');
    expect(spokenText(stageCrumb.element)).toBe('Post Preview Capture');
    await router.push(`${FashionPipeline}/stages/postPreviewCapture/overview`);
    const settings = 'button[aria-label="Schedule for Post Preview Capture"]';
    await vi.waitFor(() => expect(wrapper.find(settings).exists()).toBe(true));
    expect(wrapper.get(settings).element.closest('article')?.querySelector('input[type="number"]')).toBeNull();
    await wrapper.get(settings).trigger('click');
    await vi.waitFor(() =>
      expect(document.body.querySelector('[role="dialog"]')?.textContent).toContain('Post Preview Capture schedule'),
    );
    const dialog = document.body.querySelector('[role="dialog"]')!;
    expect(dialog.textContent).toContain('Fixed interval');
    expect(dialog.textContent).toContain('Every (minutes)');
    expect(dialog.textContent).toContain('Enable scheduled runs');
    expect(dialog.querySelector('input[type="date"]')).toBeNull();
    expect(dialog.querySelector('[aria-label="Time zone"]')).toBeNull();
    expect(dialog.textContent).not.toContain('Catalog URL');
    expect(dialog.textContent).not.toContain('Cron expression');
    const choice = (label: string) => dialog.querySelector<HTMLButtonElement>(`button[aria-label="${label}"]`)!;
    const choose = async (label: string, value: string) => {
      choice(label).click();
      const option = () =>
        [...document.body.querySelectorAll<HTMLElement>('[role="option"]')].find(
          (entry) => entry.textContent?.trim() === value,
        );
      await vi.waitFor(() => expect(option()).toBeDefined());
      option()!.click();
      await vi.waitFor(() => expect(choice(label).textContent).toContain(value));
    };
    await choose('Schedule', 'Calendar');
    await choose('Repeat', 'Monthly');
    await choose('Day of each month', 'Last day');
    expect(choice('Time zone').textContent).toContain('Asia/Tashkent');
    await choose('Time zone', 'UTC');
    const date = dialog.querySelector('input[type="date"]') as HTMLInputElement;
    date.value = '2026-12-01';
    date.dispatchEvent(new Event('input', { bubbles: true }));
    dialog.querySelector('form')!.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
    await vi.waitFor(() =>
      expect(wrapper.get(settings).element.closest('article')?.textContent).toContain(
        'Last day of each month at 09:00 (UTC) · From 2026-12-01 · Off',
      ),
    );
  });

  it('edits and saves the Post FollowUp Capture batch on its card within the field limits', async () => {
    const { wrapper } = await renderAt(`${Afisha}/pipelines`);
    const field = 'input[aria-label="Batch size for Post FollowUp Capture"]';
    await vi.waitFor(() => expect(wrapper.find(field).exists()).toBe(true));
    const batch = wrapper.get<HTMLInputElement>(field);
    const original = batch.element.value;
    expect([batch.element.min, batch.element.max, batch.element.step]).toEqual(['1', '500', '1']);
    for (const invalid of ['0', '501', '1.5', '2234234234234234']) {
      await batch.setValue(invalid);
      expect(batch.element.value).toBe(original);
    }
    await batch.setValue('');
    await batch.trigger('blur');
    expect(batch.element.value).toBe(original);
    await batch.setValue('50');
    const form = batch.element.closest('form')!;
    expect(form.querySelector('button[type="submit"]')?.textContent).toContain('Apply');
    form.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
    await vi.waitFor(() => expect(form.querySelector('button[type="submit"]')).toBeNull());
    expect(batch.element.value).toBe('50');
  });

  it('says what needs the operator on a troubled source and one quiet line on a healthy one', async () => {
    const anons = await renderAt('/sources/00000000-0000-4000-8000-000000000203');
    const rows = () => anons.wrapper.findAll('[aria-label="Attention"] [data-attention]');
    await vi.waitFor(() => expect(rows().length).toBeGreaterThan(0));
    expect(rows()[0]!.attributes('data-severity')).toBe('danger');
    expect(rows().map((row) => row.attributes('data-attention'))).toEqual(
      expect.arrayContaining(['stageFailed', 'backlog', 'hostPaused', 'refusal', 'consecutiveFailures']),
    );
    // Source-wide rows lead without a heading; each section's rows follow under its name, said once.
    const groups = anons.wrapper.findAll('[aria-label="Attention"] [data-attention-group]');
    expect(groups[0]!.attributes('data-attention-group')).toBe('source');
    expect(groups[0]!.find('[data-attention-heading]').exists()).toBe(false);
    expect(
      anons.wrapper.findAll('[aria-label="Attention"] [data-attention-heading]').map((heading) => heading.text()),
    ).toContain('Concerts');
    expect(rows().every((row) => !row.text().includes(' in Concerts'))).toBe(true);
    expect(anons.wrapper.find('[data-overview-panel="pipelines"]').exists()).toBe(false);
    anons.wrapper.unmount();
    wrappers.splice(wrappers.indexOf(anons.wrapper), 1);

    const caex = await renderAt('/sources/00000000-0000-4000-8000-000000000210');
    await vi.waitFor(() =>
      expect(caex.wrapper.find('[aria-label="Attention"] [data-attention-healthy]').exists()).toBe(true),
    );
  });

  it('opens a grid day on the Runs tab at `?day=`, and removing the day clears it', async () => {
    const path = '/sources/00000000-0000-4000-8000-000000000210';
    const { router, wrapper } = await renderAt(path);
    const failed = () => wrapper.find('[data-overview-panel="activity"] button[data-date]:has([data-mark="cross"])');
    await vi.waitFor(() => expect(failed().exists()).toBe(true));
    const day = failed().attributes('data-date')!;
    await failed().trigger('click');
    await vi.waitFor(() => expect(router.currentRoute.value.fullPath).toBe(`${path}/runs?day=${day}`));
    const tag = () => wrapper.find(`[data-activity-day="${day}"]`);
    await vi.waitFor(() => expect(tag().exists()).toBe(true));
    await vi.waitFor(() =>
      expect(wrapper.findAll('[aria-label="Runs"] [role="row"][aria-rowindex]').length).toBeGreaterThan(0),
    );
    await tag().get('button').trigger('click');
    await vi.waitFor(() => expect(router.currentRoute.value.fullPath).toBe(`${path}/runs`));
    await vi.waitFor(() => expect(tag().exists()).toBe(false));
  });

  it('starts a stage from its source card without leaving the source page', async () => {
    const path = `${Afisha}/pipelines`;
    const { router, wrapper } = await renderAt(path);
    const run = 'button[aria-label="Run post preview capture now"]';
    await vi.waitFor(() => expect(wrapper.get<HTMLButtonElement>(run).element.disabled).toBe(false));
    await wrapper.get(run).trigger('click');
    await vi.waitFor(() =>
      expect(wrapper.get(run).element.closest('article')?.textContent).toMatch(/queued|running|completed/i),
    );
    expect(router.currentRoute.value.path).toBe(path);
  });

  it('lets the operator disable an on-demand stage and pause its subscribed pipeline', async () => {
    const { router, wrapper } = await renderAt(`${FashionPipeline}/stages/postContentProcessing/overview`);
    const stageButton = (label: string) => `button[aria-label="${label} post content processing stage"]`;
    const run = 'button[aria-label="Run post content processing now"]';
    await vi.waitFor(() => expect(wrapper.find(stageButton('Disable')).exists()).toBe(true));
    await wrapper.get(stageButton('Disable')).trigger('click');
    await vi.waitFor(() => expect(wrapper.find(stageButton('Enable')).exists()).toBe(true));
    expect(wrapper.get<HTMLButtonElement>(run).element.disabled).toBe(true);
    await wrapper.get(stageButton('Enable')).trigger('click');
    await vi.waitFor(() => expect(wrapper.get<HTMLButtonElement>(run).element.disabled).toBe(false));
    await router.push(FashionPipeline);
    const control = (label: string) => wrapper.findAll('button').find((button) => button.text() === label);
    await vi.waitFor(() => expect(control('Pause pipeline')).toBeDefined());
    await control('Pause pipeline')!.trigger('click');
    await vi.waitFor(() => expect(control('Resume pipeline')).toBeDefined());
    await control('Resume pipeline')!.trigger('click');
    await vi.waitFor(() => expect(control('Pause pipeline')).toBeDefined());
  });

  it('takes the Post Content Processing batch the server accepts, and keeps it when a model is selected', async () => {
    const { wrapper } = await renderAt(`${FashionPipeline}/stages/postContentProcessing/overview`);
    const settings = 'button[aria-label="Schedule for Post Content Processing"]';
    await vi.waitFor(() => expect(wrapper.find(settings).exists()).toBe(true));
    const batch = wrapper.get<HTMLInputElement>('input[aria-label="Batch size for Post Content Processing"]');
    expect(batch.element.max).toBe('2000');
    await batch.setValue('40');
    const form = batch.element.closest('form')!;
    form.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
    await vi.waitFor(() => expect(form.querySelector('button[type="submit"]')).toBeNull());
    await wrapper.get(settings).trigger('click');
    await vi.waitFor(() =>
      expect(document.body.querySelector('[role="dialog"]')?.textContent).toContain('Post Content Processing schedule'),
    );
    const dialog = document.body.querySelector('[role="dialog"]')!;
    expect(dialog.querySelector('input[placeholder="provider/model"]')).toBeNull();
    (dialog.querySelector('button[aria-label="Processor"]') as HTMLButtonElement).click();
    const processor = () =>
      [...document.body.querySelectorAll<HTMLElement>('[role="option"]')].find(
        (item) => item.textContent?.trim() === 'Rental terms',
      );
    await vi.waitFor(() => expect(processor()).toBeDefined());
    processor()!.click();
    await flushPromises();
    const enter = (label: string, value: string) => {
      const field = [...dialog.querySelectorAll('label')].find((item) => item.textContent?.trim().startsWith(label))!;
      const input = field.querySelector('input')!;
      input.value = value;
      input.dispatchEvent(new Event('input', { bubbles: true }));
    };
    enter('Model route', 'groq/test-model');
    enter('Prompt version', '1');
    await flushPromises();
    dialog.querySelector('form')!.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
    await vi.waitFor(() => expect(document.body.querySelector('[role="dialog"]')).toBeNull());
    await vi.waitFor(() => expect(wrapper.get('[data-stage-model]').text()).toContain('test-model'));
    expect(batch.element.max).toBe('2000');
    expect(batch.element.value).toBe('40');
  });

  it('ends the bar with the account menu and collapses the sidebar to a remembered rail', async () => {
    const { wrapper } = await renderAt('/');
    await vi.waitFor(() => expect(wrapper.find('[aria-label="Health"]').exists()).toBe(true));

    await wrapper.get('button[aria-label="Account menu for Demo operator"]').trigger('click');
    await vi.waitFor(() => expect(document.body.textContent).toContain('Appearance'));
    expect(document.body.textContent).toContain('Console');

    await wrapper.get('button[aria-label="Collapse sidebar"]').trigger('click');
    expect(window.localStorage.getItem('scfd.sidebar-collapsed')).toBe('true');
    await wrapper.get('button[aria-label="Expand sidebar"]').trigger('click');
    expect(window.localStorage.getItem('scfd.sidebar-collapsed')).toBe('false');
  });
});

describe('Available', () => {
  /** The sidebar's Available entry. */
  const entry = (wrapper: Awaited<ReturnType<typeof renderAt>>['wrapper']) =>
    wrapper.get('nav[aria-label="Console"] a[href="/available"]');
  const card = (wrapper: Awaited<ReturnType<typeof renderAt>>['wrapper'], name: string) =>
    wrapper.find(`article[aria-label="${name}"]`);

  it('lists the demo’s new and turned-off entries, counts them in the sidebar and leaves the turned-on ones out', async () => {
    const { wrapper } = await renderAt('/available');
    await vi.waitFor(() => expect(card(wrapper, 'BirBir').exists()).toBe(true));
    expect(wrapper.findAll('article')).toHaveLength(6);
    expect(wrapper.findAll('section h2').map((heading) => heading.text())).toEqual(['Events', 'Listings']);
    expect(card(wrapper, 'Afisha').exists()).toBe(false);
    expect(card(wrapper, 'Kultura').text()).toContain('turned off');
    expect(card(wrapper, 'Kultura').get('a').attributes('href')).toMatch(/^\/sources\/[0-9a-f-]+$/);
    expect(entry(wrapper).text()).toContain('6');
  });

  it('puts a turned-on entry on Sources and takes it off Available, and the same for one that was turned off', async () => {
    const { router, wrapper } = await renderAt('/available');
    await vi.waitFor(() => expect(card(wrapper, 'Kultura').exists()).toBe(true));
    await wrapper.get('button[aria-label="Turn on BirBir"]').trigger('click');
    await vi.waitFor(() => expect(card(wrapper, 'BirBir').exists()).toBe(false));
    await vi.waitFor(() => expect(entry(wrapper).text()).toContain('5'));
    await wrapper.get('button[aria-label="Turn on Kultura"]').trigger('click');
    await vi.waitFor(() => expect(card(wrapper, 'Kultura').exists()).toBe(false));
    await vi.waitFor(() => expect(entry(wrapper).text()).toContain('4'));

    await router.push('/sources');
    await vi.waitFor(() => expect(wrapper.find('article[aria-label="birbir.uz"]').exists()).toBe(true));
    // Kultura.uz resumes as it was, with its sections as they stood.
    await vi.waitFor(() => expect(wrapper.find('article[aria-label="Kultura.uz"]').exists()).toBe(true));
  });

  it('leaves a source its entry turned off out of Sources', async () => {
    const { wrapper } = await renderAt('/sources');
    await vi.waitFor(() => expect(wrapper.find('article[aria-label="Afisha.uz"]').exists()).toBe(true));
    expect(wrapper.find('article[aria-label="Kultura.uz"]').exists()).toBe(false);
    expect(wrapper.get('[aria-label="Sources"]').text()).toContain('of 12 sources');
  });

  it('turns an entry off from a source’s Settings, after a confirm, and opens Available', async () => {
    const { router, wrapper } = await renderAt(`${Afisha}/settings`);
    await vi.waitFor(() => expect(wrapper.text()).toContain('Turned on for this instance'));
    const control = () => wrapper.findAll('button').find((button) => button.text() === 'Turn off');
    await control()!.trigger('click');
    await vi.waitFor(() => expect(document.body.querySelector('[role="alertdialog"]')).not.toBeNull());
    const dialog = document.body.querySelector('[role="alertdialog"]')!;
    expect(dialog.textContent).toContain('Turn off Afisha?');
    for (const name of ['Afisha.uz', 'Afisha Telegram', 'Afisha Instagram']) expect(dialog.textContent).toContain(name);
    [...dialog.querySelectorAll('button')].find((button) => button.textContent?.trim() === 'Turn off')!.click();
    await vi.waitFor(() => expect(router.currentRoute.value.name).toBe('available'));
    await vi.waitFor(() => expect(card(wrapper, 'Afisha').exists()).toBe(true));
    expect(card(wrapper, 'Afisha').text()).toContain('turned off');
  });

  it('carries the Cards | Rows switch in the bar, sharing the remembered choice', async () => {
    useGalleryView().value = 'cards';
    const { wrapper } = await renderAt('/available');
    await vi.waitFor(() => expect(card(wrapper, 'BirBir').exists()).toBe(true));
    const bar = wrapper.get('[data-app-frame-bar]');
    expect(bar.find('[aria-label="View"]').exists()).toBe(true);
    expect(wrapper.get('[aria-label="Available sources"]').find('[aria-label="View"]').exists()).toBe(false);
    const rows = bar.findAll('[aria-label="View"] button').find((button) => button.text() === 'Rows')!;
    await rows.trigger('click');
    await vi.waitFor(() => expect(wrapper.find('li[aria-label="BirBir"]').exists()).toBe(true));
    expect(window.localStorage.getItem('scfd.gallery-view')).toBe('"rows"');
  });
});

describe('the Cards | Rows switch', () => {
  it('shows only on Sources, Available and a source’s Posts, with one remembered choice for all', async () => {
    useGalleryView().value = 'cards';
    const { router, wrapper } = await renderAt('/sources');
    const bar = () => wrapper.get('[data-app-frame-bar]');
    await vi.waitFor(() => expect(wrapper.find('article[aria-label="Afisha.uz"]').exists()).toBe(true));
    expect(bar().find('[aria-label="View"]').exists()).toBe(true);

    const rows = bar()
      .findAll('[aria-label="View"] button')
      .find((button) => button.text() === 'Rows')!;
    await rows.trigger('click');
    await flushPromises();
    expect(window.localStorage.getItem('scfd.gallery-view')).toBe('"rows"');
    await vi.waitFor(() => expect(wrapper.find('li[aria-label="Afisha.uz"]').exists()).toBe(true));

    for (const [path, shown] of [
      ['/', false],
      [Afisha, false],
      [`${Afisha}/runs`, false],
      [`${Afisha}/settings`, false],
      ['/subscribers', false],
      ['/access', false],
      ['/available', true],
      [`${Afisha}/posts`, true],
    ] as const) {
      await router.push(path);
      await flushPromises();
      expect(bar().find('[aria-label="View"]').exists(), path).toBe(shown);
    }
    await vi.waitFor(() => expect(wrapper.find('[role="table"][aria-label="Posts"]').exists()).toBe(true));
    expect(
      bar()
        .findAll('[aria-label="View"] button')
        .find((button) => button.text() === 'Rows')!
        .attributes('aria-pressed'),
    ).toBe('true');
  });
});

describe('a post’s page', () => {
  it('opens from the Posts tab at its own address and keeps the source current in the sidebar', async () => {
    const { router, wrapper } = await renderAt(`${Afisha}/posts`);
    const fashionShowLink = () =>
      wrapper.findAll('a[data-post-link]').find((link) => link.text().includes('The Fashion Show Line 2026'));
    await vi.waitFor(() => expect(fashionShowLink()).toBeDefined());
    const link = fashionShowLink()!;
    expect(link.attributes('href')).toMatch(new RegExp(`^${Afisha}/posts/[0-9a-f-]+$`));
    await link.trigger('click');
    await vi.waitFor(() => expect(router.currentRoute.value.name).toBe('source-post'));
    await vi.waitFor(() => expect(wrapper.find('[aria-label="Post"] h1').exists()).toBe(true));
    expect(wrapper.findAll('h1')).toHaveLength(1);
    expect(wrapper.get('nav[aria-label="Console"] [aria-current="page"]').text()).toContain('Afisha.uz');
    const bar = () => wrapper.get('[data-app-frame-bar]').text();
    await vi.waitFor(() => expect(bar()).toContain(FashionShowTitle));
    await vi.waitFor(() => expect(wrapper.get('[aria-label="Post"]').text()).toContain('Revision 2'));
    expect(wrapper.get('[aria-label="Capture"]').text()).toContain('First seen');
    expect(wrapper.get('[aria-label="Captured text"]').text()).toContain('Показ осенних коллекций');
    expect(wrapper.find('[aria-label="Processing results"]').exists()).toBe(false);
    expect(wrapper.get('[aria-label="Post"] [aria-label="Place"]').text()).toContain(
      'Дворец творчества молодёжи · Ташкент',
    );
  });
});

describe('filters in the address', () => {
  /** Waits for the page's region, so its filters are read. */
  async function openAt(path: string, region: string) {
    const page = await renderAt(path);
    await vi.waitFor(() => expect(page.wrapper.find(`[aria-label="${region}"]`).exists()).toBe(true));
    return page;
  }
  const pressed = (wrapper: ReturnType<typeof mount>, group: string) =>
    wrapper
      .get(`[aria-label="${group}"]`)
      .findAll('button')
      .filter((button) => button.attributes('aria-pressed') === 'true')
      .map((button) => button.text());
  const searchOf = (wrapper: ReturnType<typeof mount>, label: string) =>
    wrapper.get<HTMLInputElement>(`input[aria-label="${label}"]`).element.value;

  it('keeps the Runs chip over a reload and beside the day', async () => {
    const { router, wrapper } = await openAt(`${Afisha}/runs`, 'Filter runs');
    const attention = () =>
      wrapper.findAll('[aria-label="Filter runs"] button').find((button) => button.text().includes('Needs attention'))!;
    await attention().trigger('click');
    await vi.waitFor(() => expect(router.currentRoute.value.query).toEqual({ filter: 'attention' }));

    const reloaded = await openAt(`${Afisha}/runs?filter=attention&day=2026-11-20`, 'Filter runs');
    expect(pressed(reloaded.wrapper, 'Filter runs')[0]).toContain('Needs attention');
    await reloaded.wrapper.get('[data-activity-day="2026-11-20"] button').trigger('click');
    await vi.waitFor(() => expect(reloaded.router.currentRoute.value.query).toEqual({ filter: 'attention' }));
    expect(pressed(reloaded.wrapper, 'Filter runs')[0]).toContain('Needs attention');
  });

  it('clears the Runs chip and the day together', async () => {
    const { router, wrapper } = await openAt(`${Afisha}/runs?filter=attention&day=2026-11-20`, 'Filter runs');
    const clear = () => wrapper.find('button[aria-label="Clear filters"]');
    await vi.waitFor(() => expect(clear().exists()).toBe(true));
    await clear().trigger('click');
    await vi.waitFor(() => expect(router.currentRoute.value.fullPath).toBe(`${Afisha}/runs`));
    await flushPromises();
    expect(pressed(wrapper, 'Filter runs')[0]).toContain('All');
    expect(wrapper.find('[data-activity-day]').exists()).toBe(false);
  });

  it('does not carry the Runs chip to another source', async () => {
    const { router, wrapper } = await openAt(`${Afisha}/runs?filter=attention`, 'Filter runs');
    await router.push('/sources/00000000-0000-4000-8000-000000000210/runs');
    await flushPromises();
    expect(pressed(wrapper, 'Filter runs')[0]).toContain('All');
    await router.push(`${Afisha}/runs?filter=attention`);
    await flushPromises();
    expect(pressed(wrapper, 'Filter runs')[0]).toContain('Needs attention');
  });

  it('keeps the Pipelines search and chip when a person comes back from a pipeline', async () => {
    const { router, wrapper } = await openAt('/pipelines', 'Search pipelines');
    await wrapper.get('input[aria-label="Search pipelines"]').setValue('Anons');
    await wrapper
      .findAll('[aria-label="Filter sections"] button')
      .find((button) => button.text().includes('Needs attention'))!
      .trigger('click');
    await vi.waitFor(() => expect(router.currentRoute.value.query).toEqual({ q: 'Anons', filter: 'attention' }));

    await router.push(FashionPipeline);
    await flushPromises();
    router.back();
    await vi.waitFor(() => expect(wrapper.find('[aria-label="Filter sections"]').exists()).toBe(true));
    expect(searchOf(wrapper, 'Search pipelines')).toBe('Anons');
    expect(pressed(wrapper, 'Filter sections')[0]).toContain('Needs attention');
  });

  it('keeps the Subjects search, type and year when a person comes back from a subject', async () => {
    const { router, wrapper } = await openAt('/subjects?q=fashion&type=event&year=2026', 'Search subjects');
    expect(searchOf(wrapper, 'Search subjects')).toBe('fashion');
    await vi.waitFor(() => expect(wrapper.find('[aria-label="Subjects"] li').exists()).toBe(true));
    await router.push(`/subjects/${FashionWeek}`);
    await flushPromises();
    router.back();
    await vi.waitFor(() => expect(wrapper.find('input[aria-label="Search subjects"]').exists()).toBe(true));
    expect(searchOf(wrapper, 'Search subjects')).toBe('fashion');
    expect(router.currentRoute.value.query).toEqual({ q: 'fashion', type: 'event', year: '2026' });
  });

  it('keeps the stage of a run history and the state of discoveries over a reload, each on its own tab', async () => {
    const { router, wrapper } = await openAt(`${FashionPipeline}/logs?stage=refresh`, 'Run history');
    const kinds = () =>
      wrapper.findAll('[aria-label="Run history"] [data-run-stage]').map((row) => row.attributes('data-run-stage'));
    await vi.waitFor(() => expect(kinds().length).toBeGreaterThan(0));
    expect(new Set(kinds())).toEqual(new Set(['refresh']));

    await router.push(`${FashionPipeline}/discoveries?status=failed`);
    await vi.waitFor(() => expect(wrapper.find('[aria-label="Discoveries"]').exists()).toBe(true));
    await flushPromises();
    expect(router.currentRoute.value.query).toEqual({ status: 'failed' });
    expect(wrapper.get('[aria-label="Discoveries"]').text()).toContain('Failed');
  });

  it('reads a filter the page does not know as none', async () => {
    const { wrapper } = await openAt('/pipelines?filter=nonsense', 'Filter sections');
    expect(pressed(wrapper, 'Filter sections')[0]).toContain('All');
  });
});

describe('signing in', () => {
  /** The page's own answers: Identity is on, and the session is `signedIn` until it ends. */
  function identityApi(signedIn: boolean) {
    const state = { signedIn };
    vi.stubEnv('MODE', 'http');
    vi.stubGlobal(
      'fetch',
      vi.fn(async (input: RequestInfo | URL) => {
        const url = new URL(input instanceof Request ? input.url : String(input), window.location.origin);
        if (url.pathname === '/api/console/access')
          return Response.json({
            data: { isIdentityEnabled: true, hasAccess: state.signedIn, isOperator: true, scopes: ['pipelines:read'] },
          });
        if (url.pathname === '/api/identity/session')
          return Response.json({
            data: state.signedIn
              ? { isAuthenticated: true, person: { sub: 'p1', name: 'Reviewer' }, csrfToken: 'token' }
              : { isAuthenticated: false },
          });
        return state.signedIn ? Response.json({ data: [] }) : new Response(null, { status: 401 });
      }),
    );
    return state;
  }
  const signInOf = (wrapper: ReturnType<typeof mount>) =>
    wrapper.findAll('a').find((link) => link.attributes('href')?.startsWith('/api/identity/sign-in'));
  const returnUrlOf = (wrapper: ReturnType<typeof mount>) =>
    new URL(signInOf(wrapper)!.attributes('href')!, window.location.origin).searchParams.get('returnUrl');

  it('returns a signed-out person to the link they opened', async () => {
    identityApi(false);
    const path = `${Afisha}/runs?day=2026-11-20&filter=attention`;
    const { wrapper } = await renderAt(path);
    await vi.waitFor(() => expect(signInOf(wrapper)).toBeDefined());
    expect(returnUrlOf(wrapper)).toBe(path);
  });

  it('returns a person whose session ended to the page and filters they had', async () => {
    // The clock is ours, so the poll that finds the session gone comes at once.
    vi.useFakeTimers({ shouldAdvanceTime: true });
    const session = identityApi(true);
    const path = '/pipelines?q=Anons&filter=attention';
    const { wrapper } = await renderAt(path);
    await vi.waitFor(() => expect(wrapper.find('[aria-label="Pipelines"]').exists()).toBe(true));
    session.signedIn = false;
    await vi.advanceTimersByTimeAsync(5000);
    expect(signInOf(wrapper)).toBeDefined();
    expect(returnUrlOf(wrapper)).toBe(path);
  });
});
