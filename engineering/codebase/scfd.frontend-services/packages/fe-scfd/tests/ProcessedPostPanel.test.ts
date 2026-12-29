import { defineComponent, h, shallowRef, type PropType } from 'vue';
import { flushPromises, mount } from '@vue/test-utils';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { ResultExtensions } from '@wod-sdk-beta/fe/foundation/results';
import type { ScfdConsole } from '../src/admin/scfdConsole/ScfdConsole';
import type {
  ContentSourceOverviewModel,
  ContentSourceProcessedPostDetailsModel,
  ContentSourceProcessedPostModel,
} from '../src/contracts';
import { ConsoleLanguage, showConsoleLanguage } from '../src/admin/scfdConsole/ConsoleLanguage';
import PhotoGallery from '../src/admin/scfdConsole/PhotoGallery.vue';
import ProcessedPostPanel from '../src/admin/scfdConsole/ProcessedPostPanel.vue';
import { createScfdClient } from '../src/kit';

let session: ScfdConsole;
vi.mock('../src/admin/scfdConsole/ScfdConsole', async (importOriginal) => ({
  ...(await importOriginal<typeof import('../src/admin/scfdConsole/ScfdConsole')>()),
  useScfdConsole: () => session,
}));
const wrappers: ReturnType<typeof mount>[] = [];
afterEach(async () => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
  await showConsoleLanguage(ConsoleLanguage.English);
});

/** Renders a link with the place it names, so a test can read where it goes. */
const LinkStub = defineComponent({
  props: { to: { type: Object as PropType<Record<string, unknown>>, required: true } },
  setup(props, { slots }) {
    return () => h('a', { 'data-to': JSON.stringify(props.to) }, slots.default?.());
  },
});

const source = {
  contentSourceId: 'afisha',
  name: 'Afisha.uz',
  platformInstanceType: 'other',
} as unknown as ContentSourceOverviewModel;
const RunId = '1b9d6bcd-bbfd-4b2d-9b5d-ab8dfbbd4bed';
const Answered = '2026-11-19T09:00:00Z';

const runway: ContentSourceProcessedPostModel = {
  postId: 'runway',
  title: 'Показ мод The Fashion Show Line 2026',
  url: 'https://www.afisha.uz/ru/fashion/1',
  revision: 2,
  type: 'event',
  firstSeenAt: new Date().toISOString(),
  status: 'live',
  language: 'ru',
  imageUrl: 'https://www.afisha.uz/media/runway.jpg',
  tags: {
    status: 'done',
    isParked: false,
    failureCount: 0,
    isCurrent: true,
    subjectType: 'event',
    domains: [
      { key: 'style-fashion/womens-fashion', label: "Women's Fashion", isPrimary: true },
      { key: 'style-fashion', label: 'Style & Fashion', isPrimary: false },
      { key: 'retail', label: 'Retail', isPrimary: false },
      { key: 'showrooms', label: 'Showrooms', isPrimary: false },
      { key: 'autumn', label: 'Autumn', isPrimary: false },
    ],
    topics: ['fashion-show', 'runway', 'autumn-collections', 'designers', 'tashkent', 'fashion'],
    about: 'a runway show of autumn collections',
    timeframeType: 'upcoming',
    titleEn: 'Fashion show: The Fashion Show Line 2026',
    confidence: 0.94,
    flags: [{ field: 'timeframe', reason: 'the post states no date', proposed: 'upcoming' }],
    answer: {
      provider: 'anthropic',
      model: 'claude-haiku-5-5',
      promptVersion: 2,
      costMicroUsd: 300,
      latencyMs: 1840,
      inputTokens: 1240,
      outputTokens: 186,
      answeredAt: Answered,
    },
  },
  extraction: {
    useCaseType: 'extract-event',
    status: 'done',
    isParked: false,
    failureCount: 0,
    roleType: 'announcement',
    event: {
      name: 'The Fashion Show Line',
      editionLabel: '2026',
      languages: ['uz', 'en'],
      occurrences: [{ starts: '2026-11-21', ends: '2026-11-23', precisionLevel: 'day', certaintyType: 'stated' }],
      venue: 'Youth Creativity Palace',
      city: 'Tashkent',
      country: 'UZ',
      formatType: 'runway',
      accessType: 'ticketed',
      prices: [{ amount: 150000, currency: 'UZS', label: 'entry' }],
    },
    flags: [{ field: 'occurrences[0].ends', reason: 'the post states no end', proposed: '2026-11-23' }],
    answer: {
      provider: 'anthropic',
      model: 'claude-haiku-5-5',
      promptVersion: 3,
      costMicroUsd: 1120,
      latencyMs: 2410,
      inputTokens: 2380,
      outputTokens: 412,
      answeredAt: '2026-11-19T10:00:00Z',
    },
  },
};

const runwayDetails: ContentSourceProcessedPostDetailsModel = {
  post: runway,
  evidence: [
    { field: 'occurrences[0]', certaintyType: 'stated', quotes: ['The show runs on 21–23 November'] },
    { field: 'prices[0]', quotes: ["Tickets from 150 000 so'm"] },
    { field: 'registration.deadline', value: '2026-11-10', quotes: ['Register by 10 November'] },
    { field: 'languages', certaintyType: 'stated', quotes: ['The show is in Uzbek and English'] },
  ],
  passes: [
    {
      passType: 'post-tags',
      status: 'done',
      isParked: false,
      failureCount: 0,
      inferenceId: RunId,
      answer: runway.tags.answer,
      attempts: [],
    },
    {
      passType: 'extract-event',
      status: 'done',
      isParked: false,
      failureCount: 0,
      answer: runway.extraction!.answer,
      attempts: [],
    },
  ],
};

/** A post the AI tagged as no subject: no extraction, no url and no pass past the tags. */
const bare: ContentSourceProcessedPostDetailsModel = {
  post: {
    postId: 'essay',
    title: 'A guide to the season’s fabrics',
    revision: 1,
    type: 'other',
    firstSeenAt: new Date().toISOString(),
    status: 'live',
    tags: {
      status: 'done',
      isParked: false,
      failureCount: 0,
      isCurrent: true,
      subjectType: 'none',
      domains: [],
      topics: [],
      flags: [],
      answer: { provider: 'openai', model: 'gpt-5-mini', answeredAt: Answered },
    },
  },
  evidence: [],
  passes: [
    {
      passType: 'post-tags',
      status: 'done',
      isParked: false,
      failureCount: 0,
      answer: { provider: 'openai', model: 'gpt-5-mini', answeredAt: Answered },
      attempts: [],
    },
  ],
};

function open(details: ContentSourceProcessedPostDetailsModel, imageUrls: readonly string[] = []) {
  const read = vi.fn(async () => ResultExtensions.ok(details));
  const photos = vi.fn(async () =>
    ResultExtensions.ok({ items: [{ postId: details.post.postId, imageUrls }], total: 1 }),
  );
  const pageTitle = shallowRef<string>();
  session = {
    overviewOf: () => source,
    readPostProcessing: async () => ResultExtensions.ok([]),
    readContentSourceProcessedPost: read,
    queryContentSourcePosts: photos,
    pageTitle,
  } as unknown as ScfdConsole;
  const wrapper = mount(ProcessedPostPanel, {
    props: { contentSourceId: 'afisha', postId: 'runway' },
    global: { stubs: { ConsoleLink: LinkStub } },
  });
  wrappers.push(wrapper);
  return { wrapper, read, photos, pageTitle };
}

const sectionNames = (wrapper: ReturnType<typeof mount>) =>
  wrapper.findAll('section').map((section) => section.attributes('aria-label'));

describe('processed post page', () => {
  it('shows the photo before the post metadata and sections', async () => {
    // `ConsoleLooks.browser.ts` shows the photo uncropped with no blur over it, and the sizes of this page's words.
    const { wrapper, read, pageTitle } = open(runwayDetails);
    expect(wrapper.text()).toContain('Reading the processed post…');
    await flushPromises();

    expect(read).toHaveBeenCalledWith('afisha', 'runway', expect.any(AbortSignal));
    expect(wrapper.text()).not.toContain('Reading the processed post…');
    expect(sectionNames(wrapper)).toEqual(['Photos', 'Tags', 'Links', 'Event extraction', 'Processing passes']);
    expect(wrapper.findAll('[data-processed-side] section').map((section) => section.attributes('aria-label'))).toEqual(
      ['Tags', 'Links'],
    );
    const header = wrapper.get('[aria-label="Post header"] header');
    expect(header.find('h1').exists()).toBe(false);
    expect(header.find('a[data-to]').exists()).toBe(false);
    expect(header.get('img').attributes('src')).toBe('https://www.afisha.uz/media/runway.jpg');
    expect(header.getComponent(PhotoGallery).props('fixedHeight')).toBe(true);
    expect(header.get('ul[aria-label="Subject type and processing method"]').text()).toBe('event');
    expect(header.find('p').exists()).toBe(false);
    expect(header.find('[data-post-metadata]').exists()).toBe(false);
    expect(header.get('a[target="_blank"]').attributes('href')).toBe('https://www.afisha.uz/ru/fashion/1');
    expect(header.get('[data-provider-pill]').attributes('aria-label')).toBe('Claude Haiku 5.5');
    expect(pageTitle.value).toBe(runway.title);
    expect(JSON.parse(wrapper.get('a[data-to]').attributes('data-to')!)).toEqual({
      kind: 'source',
      id: 'afisha',
      tab: 'processed',
    });
    expect(wrapper.get('a[data-to]').text()).toContain('Processed posts of Afisha.uz');
  });

  it('puts the title, its English line and the post dates above the page, ahead of the photo frame and the grid', async () => {
    const { wrapper } = open(runwayDetails);
    await flushPromises();

    const title = wrapper.get('header[data-post-title]');
    expect(title.get('h1').text()).toBe(runway.title);
    expect(title.get('p').text()).toBe('Fashion show: The Fashion Show Line 2026');
    const metadata = title.get('[data-post-metadata]');
    expect(metadata.findAll('[data-post-age]').map((age) => age.attributes('data-post-age'))).toEqual(['collected']);
    expect(metadata.get('[data-post-language]').text()).toBe('Post language · Russian');
    expect(metadata.find('[data-post-removed]').exists()).toBe(false);

    const frame = wrapper.get('[aria-label="Post header"]');
    expect(title.element.compareDocumentPosition(frame.element) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(frame.element.parentElement!.contains(title.element)).toBe(false);
    expect(wrapper.findAll('h1')).toHaveLength(1);
  });

  it('marks a removed post beside its dates under the title and leaves out an English line that repeats it', async () => {
    const { wrapper } = open({
      ...runwayDetails,
      post: {
        ...runway,
        status: 'gone',
        postedAt: new Date(Date.now() - 16 * 60 * 60_000).toISOString(),
        language: 'und',
        tags: { ...runway.tags, titleEn: runway.title.toUpperCase() },
      },
    });
    await flushPromises();

    const title = wrapper.get('header[data-post-title]');
    expect(title.find('p').exists()).toBe(false);
    const metadata = title.get('[data-post-metadata]');
    expect(metadata.findAll('[data-post-age]').map((age) => age.attributes('data-post-age'))).toEqual([
      'posted',
      'collected',
    ]);
    expect(metadata.find('[data-post-language]').exists()).toBe(false);
    expect(metadata.get('[data-post-removed]').text()).toBe('removed');
    expect(wrapper.get('[aria-label="Post header"]').find('[data-post-removed]').exists()).toBe(false);
  });

  it('uses every image from the captured post in its original order', async () => {
    const images = Array.from({ length: 6 }, (_, index) => `https://www.afisha.uz/media/runway-${index + 1}.jpg`);
    const { wrapper, photos } = open(runwayDetails, images);
    await flushPromises();

    expect(photos).toHaveBeenCalledWith('afisha', { postId: 'runway', limit: 1 }, expect.any(AbortSignal));
    const gallery = wrapper.get('[data-post-images="6"]');
    expect(gallery.findAll('img').map((image) => image.attributes('src'))).toEqual(images.slice(0, 5));
    expect(gallery.get('button[aria-label="View all 6 photos"]').text()).toBe('+1');
  });

  it('shows every tag with no count cut, the about line and an unsure tag with its reason and proposal', async () => {
    const { wrapper } = open(runwayDetails);
    await flushPromises();
    const section = wrapper.get('[aria-label="Tags"]');
    expect(section.text()).toContain('event');
    expect(section.text()).toContain("Women's Fashion");
    expect(section.text()).toContain('style-fashion/womens-fashion');
    expect(section.findAll('ul[aria-label="Other domains"] li').map((item) => item.text())).toEqual([
      'Style & Fashion',
      'Retail',
      'Showrooms',
      'Autumn',
    ]);
    expect(section.findAll('ul[aria-label="Topics"] li').map((item) => item.text())).toEqual([
      '#fashion-show',
      '#runway',
      '#autumn-collections',
      '#designers',
      '#tashkent',
      '#fashion',
    ]);
    expect(section.text()).not.toMatch(/\+\d/);
    expect(section.text()).toContain('upcoming');
    expect(section.text()).toContain('a runway show of autumn collections');
    const flags = section.get('ul[aria-label="Unsure tags"]');
    expect(flags.text()).toContain('Timeframe');
    expect(flags.text()).toContain('the post states no date → upcoming');
  });

  it('shows each extracted field as a labelled row with its certainty, its flag inline and its evidence quote under it', async () => {
    const { wrapper } = open(runwayDetails);
    await flushPromises();
    const section = wrapper.get('[aria-label="Event extraction"]');
    expect(section.get('[data-role]').text()).toBe('announcement');
    expect(section.find('[data-status]').exists()).toBe(false);
    const rows = section.findAll('li[data-field]');
    expect(rows.map((row) => row.attributes('data-field'))).toEqual([
      'name',
      'occurrences[0]',
      'place',
      'formatType',
      'accessType',
      'prices[0]',
      'registration.deadline',
      'languages',
    ]);
    const dates = section.get('li[data-field="occurrences[0]"]');
    expect(dates.text()).toContain('Dates');
    expect(dates.text()).toContain('21–23 Nov');
    expect(dates.get('[data-certainty]').text()).toBe('stated');
    expect(dates.get('[data-flag="occurrences[0].ends"]').text()).toContain('the post states no end → 2026-11-23');
    const quote = dates.get('blockquote[data-evidence]');
    expect(quote.text()).toBe('“The show runs on 21–23 November”');
    expect(section.get('li[data-field="prices[0]"]').text()).toContain('150,000 UZS entry');
    expect(section.get('li[data-field="prices[0]"] blockquote').text()).toContain("Tickets from 150 000 so'm");
    expect(section.get('li[data-field="registration.deadline"]').text()).toContain('2026-11-10');
    expect(section.get('li[data-field="registration.deadline"] blockquote').text()).toContain(
      'Register by 10 November',
    );
    expect(section.get('li[data-field="place"]').text()).toContain('Youth Creativity Palace, Tashkent, UZ');
    expect(section.get('li[data-field="place"]').find('blockquote').exists()).toBe(false);
    expect(section.get('li[data-field="languages"]').text()).toContain('Uzbek, English');
    expect(section.get('li[data-field="languages"] blockquote').text()).toBe('“The show is in Uzbek and English”');
  });

  it('lists each AI pass with its brand mark, model, start, duration, cost, tokens and run', async () => {
    const { wrapper } = open(runwayDetails);
    await flushPromises();
    const passes = wrapper.findAll('[aria-label="Processing passes"] li[data-pass]');
    expect(passes.map((pass) => pass.attributes('data-pass'))).toEqual(['post-tags', 'extract-event']);
    const tags = passes[0]!;
    expect(tags.get('[data-pass-brand] [data-ai-brand]').attributes('data-ai-brand')).toBe('claude');
    expect(tags.text()).toContain('Tags');
    expect(tags.text()).toContain('Claude Haiku 5.5');
    expect(tags.text()).toContain('Cost$0.0003');
    expect(tags.text()).toContain('Duration1.8s');
    expect(tags.text()).toContain('Tokens1,240 in · 186 out');
    expect(tags.text()).toMatch(/Ran.*19 Nov 2026/);
    expect(tags.text()).toContain('Promptp2');
    expect(tags.text()).toContain('Run1b9d6bcd');
    expect(tags.get('dd[title="' + RunId + '"]').text()).toBe('1b9d6bcd');
    const event = passes[1]!;
    expect(event.text()).toContain('Event extraction');
    expect(event.text()).toContain('Cost$0.0011');
    expect(event.text()).toContain('Tokens2,380 in · 412 out');
    expect(event.text()).not.toContain('Run');
  });

  it('labels recorded rules separately from the model that extracted the record', async () => {
    const [tags, extraction] = runwayDetails.passes;
    const { wrapper } = open({
      ...runwayDetails,
      passes: [{ ...tags!, answer: { rule: 'section-implied@1', answeredAt: Answered } }, extraction!],
    });
    await flushPromises();
    const passes = wrapper.get('[aria-label="Processing passes"]');
    const rule = passes.get('[data-pass="post-tags"]');
    expect(rule.text()).toContain('Section rule');
    expect(rule.text()).not.toContain('Unknown provider');
    expect(rule.find('[data-ai-brand]').exists()).toBe(false);
    expect(passes.get('[data-pass="extract-event"]').text()).toContain('Claude Haiku 5.5');
  });

  it('rewords a mounted page when the language changes', async () => {
    const { wrapper } = open(runwayDetails);
    await flushPromises();
    await showConsoleLanguage(ConsoleLanguage.Russian);
    await flushPromises();

    expect(wrapper.find('[aria-label="Данные мероприятия"]').exists()).toBe(true);
    expect(wrapper.get('li[data-field="formatType"]').text()).toContain('показ мод');
    expect(wrapper.get('li[data-field="occurrences[0]"] blockquote').text()).toBe('«The show runs on 21–23 November»');
    const tags = wrapper.get('li[data-pass="post-tags"]').text();
    expect(tags).toContain('Стоимость0,0003\u00a0$');
    expect(tags).toContain('вход: 1\u00a0240 · выход: 186');

    await showConsoleLanguage(ConsoleLanguage.Uzbek);
    await flushPromises();
    expect(wrapper.get('li[data-field="formatType"]').text()).toContain('moda namoyishi');
    expect(wrapper.get('h1').text()).toBe(runway.title);
  });

  it('links the captured post and the original', async () => {
    const { wrapper } = open(runwayDetails);
    await flushPromises();
    const links = wrapper.get('[aria-label="Links"]');
    const post = links.get('a[data-to]');
    expect(post.text()).toBe('Open post');
    expect(JSON.parse(post.attributes('data-to')!)).toEqual({
      kind: 'source',
      id: 'afisha',
      tab: 'posts',
      post: 'runway',
    });
    const original = links.get('a[target="_blank"]');
    expect(original.text()).toBe('Open original');
    expect(original.attributes('href')).toBe('https://www.afisha.uz/ru/fashion/1');
    expect(original.attributes('rel')).toBe('noopener noreferrer');
  });

  it('hides a section the post has no data for: no extraction, no original, no later pass', async () => {
    const { wrapper } = open(bare);
    await flushPromises();
    expect(sectionNames(wrapper)).toEqual(['Tags', 'Links', 'Processing passes']);
    expect(wrapper.find('[aria-label$="extraction"]').exists()).toBe(false);
    expect(wrapper.find('[aria-label="Links"] a[target="_blank"]').exists()).toBe(false);
    expect(wrapper.find('[aria-label="Links"] a[data-to]').exists()).toBe(true);
    expect(wrapper.findAll('li[data-pass]')).toHaveLength(1);
    expect(wrapper.find('ul[aria-label="Other domains"]').exists()).toBe(false);
    expect(wrapper.find('ul[aria-label="Topics"]').exists()).toBe(false);
    const header = wrapper.get('[aria-label="Post header"] header');
    expect(header.find('img').exists()).toBe(false);

    const none = open({ ...bare, passes: [] });
    await flushPromises();
    expect(none.wrapper.find('[aria-label="Processing passes"]').exists()).toBe(false);
  });

  it('puts two map links after the Place row value, carrying the encoded place text', async () => {
    const place = 'Youth Creativity Palace, Tashkent, UZ';
    const { wrapper } = open(runwayDetails);
    await flushPromises();
    const links = wrapper.findAll('li[data-field="place"] a[data-map-provider]');
    expect(links).toHaveLength(2);
    for (const link of links) expect(link.attributes('href')).toContain(encodeURIComponent(place));
    expect(wrapper.find('li[data-field="prices[0]"] a[data-map-provider]').exists()).toBe(false);
    const { wrapper: bare } = open({
      ...runwayDetails,
      post: {
        ...runway,
        extraction: {
          ...runway.extraction!,
          event: { ...runway.extraction!.event!, venue: undefined, city: undefined, country: undefined },
        },
      },
    });
    await flushPromises();
    expect(bare.find('[data-map-provider]').exists()).toBe(false);
  });

  it('shows an extraction that did not finish as a warning with its error and no field rows, and a failed tags answer as a line', async () => {
    const failedExtraction = {
      ...runwayDetails,
      post: {
        ...runway,
        extraction: {
          ...runway.extraction!,
          status: 'failed',
          errorType: 'answerInvalid',
          event: undefined,
          roleType: undefined,
        },
      },
      evidence: [],
      passes: [
        runwayDetails.passes[0]!,
        {
          passType: 'extract-event',
          status: 'failed',
          errorType: 'answerInvalid',
          answer: runway.extraction!.answer,
          attempts: [],
        },
      ],
    } as ContentSourceProcessedPostDetailsModel;
    const { wrapper } = open(failedExtraction);
    await flushPromises();
    const section = wrapper.get('[aria-label="Event extraction"]');
    expect(section.get('[data-status]').text()).toBe('failed');
    expect(section.text()).toContain('answerInvalid');
    expect(section.find('li[data-field]').exists()).toBe(false);
    expect(section.get('ul[aria-label="Other unsure fields"]').text()).toContain('occurrences[0].ends');
    expect(wrapper.get('li[data-pass="extract-event"]').text()).toContain('failed');

    const tagsFailed = open({
      ...bare,
      post: { ...bare.post, tags: { ...bare.post.tags, status: 'failed', errorType: 'providerUnavailable' } },
    });
    await flushPromises();
    expect(tagsFailed.wrapper.get('[aria-label="Tags"] [role="status"]').text()).toBe(
      'Tagging failed · providerUnavailable',
    );
  });

  it('says it could not read the post, offers a retry and the captured post, and reads again', async () => {
    const read = vi
      .fn()
      .mockResolvedValueOnce(ResultExtensions.fail({ kind: 'offline' }))
      .mockResolvedValueOnce(ResultExtensions.ok(runwayDetails));
    session = {
      overviewOf: () => source,
      readContentSourceProcessedPost: read,
      queryContentSourcePosts: vi.fn(async () => ResultExtensions.fail({ kind: 'offline' })),
      pageTitle: shallowRef<string>(),
    } as unknown as ScfdConsole;
    const wrapper = mount(ProcessedPostPanel, {
      props: { contentSourceId: 'afisha', postId: 'runway' },
      global: { stubs: { ConsoleLink: LinkStub } },
    });
    wrappers.push(wrapper);
    await flushPromises();
    expect(wrapper.text()).toContain('This processed post could not be loaded.');
    const post = wrapper.findAll('a[data-to]').find((link) => link.text() === 'Open the post')!;
    expect(JSON.parse(post.attributes('data-to')!)).toMatchObject({ tab: 'posts', post: 'runway' });
    await wrapper
      .findAll('button')
      .find((button) => button.text() === 'Retry')!
      .trigger('click');
    await flushPromises();
    expect(read).toHaveBeenCalledTimes(2);
    expect(wrapper.get('h1').text()).toBe(runway.title);
  });

  it('names the page for the trail while it is open and clears it on leaving', async () => {
    const { wrapper, pageTitle } = open(runwayDetails);
    expect(pageTitle.value).toBeUndefined();
    await flushPromises();
    expect(pageTitle.value).toBe(runway.title);
    wrapper.unmount();
    expect(pageTitle.value).toBeUndefined();
  });
});

describe('processed post page, parked passes', () => {
  it('says which passes were given up beside the tags, the extraction and each pass', async () => {
    const parked = { isParked: true, failureCount: 12 } as const;
    const failed = { ...parked, status: 'failed', errorType: 'badRequest' } as const;
    const { wrapper } = open({
      ...runwayDetails,
      post: {
        ...runway,
        tags: { ...runway.tags, ...parked, isCurrent: false },
        extraction: { ...runway.extraction!, ...failed, event: undefined },
      },
      passes: [
        { ...runwayDetails.passes[0]!, ...parked },
        { ...runwayDetails.passes[1]!, ...failed },
      ],
    });
    await flushPromises();
    const words = 'Gave up after 12 tries';
    expect(wrapper.get('section[aria-label="Tags"] [data-parked="post-tags"]').text()).toBe(words);
    expect(wrapper.get('[aria-label="Event extraction"] [data-parked="extract-event"]').text()).toBe(words);
    const passes = wrapper.findAll('[aria-label="Processing passes"] [data-parked]');
    expect(passes.map((pill) => pill.attributes('data-parked'))).toEqual(['post-tags', 'extract-event']);
    await passes[0]!.trigger('focus');
    await vi.waitFor(() => {
      expect(document.body.textContent).toContain('processing rerun --posts runway --use-case post-tags');
    });
    expect(document.body.textContent).toContain('The answer shown is from an earlier try.');
  });
});

describe('processed post route', () => {
  it('reads one processed post from `api/content-sources/{id}/processed/{postId}` and refuses a malformed body', async () => {
    const fetch = vi.fn<typeof globalThis.fetch>(async (input) => {
      const path = new URL(String(input), 'https://console.example/').pathname;
      return path.endsWith('/missing')
        ? Response.json({ title: 'Not found' }, { status: 404 })
        : path.endsWith('/broken')
          ? Response.json({ data: { post: {} } })
          : Response.json({ data: runwayDetails });
    });
    const api = createScfdClient({ fetch });
    const found = await api.getContentSourceProcessedPost!('afisha', 'runway');
    expect(found.ok && found.value.evidence[0]?.quotes[0]).toBe('The show runs on 21–23 November');
    expect(found.ok && found.value.passes[0]?.inferenceId).toBe(RunId);
    expect(new URL(String(fetch.mock.calls[0]![0]), 'https://console.example/').pathname).toBe(
      '/api/content-sources/afisha/processed/runway',
    );
    expect((await api.getContentSourceProcessedPost!('afisha', 'missing')).ok).toBe(false);
    expect((await api.getContentSourceProcessedPost!('afisha', 'broken')).ok).toBe(false);
  });
});
