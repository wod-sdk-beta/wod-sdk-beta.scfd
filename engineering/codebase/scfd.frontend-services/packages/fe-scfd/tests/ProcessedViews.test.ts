import { defineComponent, h, nextTick, ref, type PropType } from 'vue';
import { flushPromises, mount } from '@vue/test-utils';
import { ArrowUpRight, Calendar, Megaphone, ZoomIn } from 'lucide-vue-next';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { ResultExtensions } from '@wod-sdk-beta/fe/foundation/results';
import { useLoadMore } from '@wod-sdk-beta/fe/foundation/virtualization';
import { LoadMoreButton } from '@wod-sdk-beta/fe/presentation/actions';
import { InertPillVariant } from '@wod-sdk-beta/fe/presentation/display';
import type { ScfdConsole } from '../src/admin/scfdConsole/ScfdConsole';
import type {
  ContentSourceOverviewModel,
  ContentSourceProcessedPage,
  ContentSourceProcessedPostModel,
  ContentSourceProcessedQuery,
} from '../src/contracts';
import { createScfdClient } from '../src/kit';
import ContentSourceProcessedTab from '../src/admin/scfdConsole/ContentSourceProcessedTab.vue';
import { hasIcon } from './Icons';
import { eventKindIcons } from '../src/admin/scfdConsole/EventKindIcons';
import ProcessedPostCard from '../src/admin/scfdConsole/ProcessedPostCard.vue';
import ProcessedPostPanel from '../src/admin/scfdConsole/ProcessedPostPanel.vue';
import ProviderMark from '../src/admin/scfdConsole/ProviderMark.vue';
import {
  answerLine,
  costText,
  latencyText,
  markLabel,
  provenanceLines,
  tokenCount,
  tokensText,
} from '../src/admin/scfdConsole/ModelAnswerWords';
import { certaintyTone, tagFlagLabel, unsureFlags } from '../src/admin/scfdConsole/TagWords';
import { ConsoleLanguage, showConsoleLanguage } from '../src/admin/scfdConsole/ConsoleLanguage';
import { eventLines } from '../src/admin/scfdConsole/EventWords';
import { extractionRows } from '../src/admin/scfdConsole/ExtractionRowWords';
import { OutcomeWords, parkedWords, shortRunId } from '../src/admin/scfdConsole/ProcessingPassWords';

let session: ScfdConsole;
vi.mock('../src/admin/scfdConsole/ScfdConsole', async (importOriginal) => ({
  ...(await importOriginal<typeof import('../src/admin/scfdConsole/ScfdConsole')>()),
  useScfdConsole: () => session,
}));
/** The SDK's own `useLoadMore`, watched so a test can read the options a tab passes it. */
vi.mock('@wod-sdk-beta/fe/foundation/virtualization', async (importOriginal) => {
  const actual = await importOriginal<typeof import('@wod-sdk-beta/fe/foundation/virtualization')>();
  return { ...actual, useLoadMore: vi.fn(actual.useLoadMore) };
});
const loadMoreOptions = () => vi.mocked(useLoadMore).mock.calls.at(-1)![0];
/** A console session that answers processed reads with `query` and records each read failure it is told of. */
function sessionOf(query: ReturnType<typeof vi.fn>) {
  return { queryContentSourceProcessed: query, reportReadFailure: vi.fn() } as unknown as ScfdConsole;
}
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
  isAvailable: true,
  name: 'Afisha.uz',
  platformInstanceType: 'other',
  processedCount: 8,
  sections: [{ pipelineId: 'fashion' }],
} as unknown as ContentSourceOverviewModel;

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
    ],
    topics: ['fashion-show'],
    about: 'a runway show of autumn collections',
    timeframeType: 'upcoming',
    titleEn: 'Fashion show: The Fashion Show Line 2026',
    confidence: 0.94,
    flags: [{ field: 'timeframe', reason: 'unsure', proposed: 'upcoming' }],
    answer: {
      provider: 'anthropic',
      model: 'claude-haiku-5-5',
      promptVersion: 2,
      costMicroUsd: 300,
      latencyMs: 1840,
      inputTokens: 1240,
      outputTokens: 186,
      answeredAt: '2026-11-19T09:00:00Z',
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
      answeredAt: '2026-11-19T09:00:00Z',
    },
  },
};
const essay: ContentSourceProcessedPostModel = {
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
    answer: { provider: 'openai', model: 'gpt-5-mini', promptVersion: 1, answeredAt: '2026-11-19T09:00:00Z' },
  },
};

const showroom: ContentSourceProcessedPostModel = {
  postId: 'showroom',
  title: 'Autumn collections at a showroom',
  revision: 1,
  type: 'other',
  firstSeenAt: new Date().toISOString(),
  status: 'live',
  language: 'uz',
  tags: {
    status: 'done',
    isParked: false,
    failureCount: 0,
    isCurrent: false,
    subjectType: 'event',
    domains: [
      { key: 'style-fashion/designer-clothing', label: 'Designer Clothing', isPrimary: true },
      { key: 'a', label: 'Style & Fashion', isPrimary: false },
      { key: 'b', label: 'Retail', isPrimary: false },
      { key: 'c', label: 'Showrooms', isPrimary: false },
      { key: 'd', label: 'Autumn', isPrimary: false },
    ],
    topics: ['showroom', 'autumn', 'collections', 'designers', 'tashkent', 'fashion'],
    flags: [],
    answer: {
      provider: 'google',
      model: 'gemini-2.5-flash',
      promptVersion: 2,
      costMicroUsd: 540,
      answeredAt: '2026-11-19T09:00:00Z',
    },
  },
  extraction: {
    useCaseType: 'extract-event',
    status: 'failed',
    isParked: false,
    failureCount: 0,
    errorType: 'answerInvalid',
    flags: [],
    answer: { provider: 'openai', model: 'gpt-5-mini', promptVersion: 3, answeredAt: '2026-11-19T10:00:00Z' },
  },
};
const mystery: ContentSourceProcessedPostModel = {
  postId: 'mystery',
  title: 'A note',
  revision: 1,
  type: 'other',
  firstSeenAt: new Date().toISOString(),
  status: 'gone',
  tags: {
    status: 'failed',
    isParked: false,
    failureCount: 0,
    errorType: 'providerUnavailable',
    isCurrent: true,
    domains: [],
    topics: [],
    flags: [],
    answer: { provider: 'acme', model: 'zeta-1', answeredAt: '2026-11-19T09:00:00Z' },
  },
};

const flat: ContentSourceProcessedPostModel = {
  postId: 'flat',
  title: '2 xonali kvartira ijaraga',
  url: 'https://olx.example/flat',
  revision: 1,
  type: 'listing',
  firstSeenAt: new Date().toISOString(),
  status: 'live',
  tags: {
    status: 'done',
    isParked: false,
    failureCount: 0,
    isCurrent: true,
    subjectType: 'listing',
    domains: [{ key: 'real-estate', label: 'Real estate', isPrimary: true }],
    topics: ['rent'],
    flags: [],
    answer: { provider: 'openai', model: 'gpt-5-mini', promptVersion: 4, answeredAt: '2026-11-19T09:00:00Z' },
  },
  extraction: {
    useCaseType: 'extract-listing',
    status: 'done',
    isParked: false,
    failureCount: 0,
    roleType: 'mention',
    listing: {
      offerType: 'rent',
      propertyType: 'apartment',
      price: { amount: 500, currency: 'USD', label: 'month' },
      rooms: 2,
      areaM2: 54,
      floor: 3,
      buildingFloors: 9,
      district: 'Chilonzor',
      city: 'Tashkent',
    },
    flags: [],
    answer: { provider: 'openai', model: 'gpt-5-mini', promptVersion: 3, answeredAt: '2026-11-19T09:00:00Z' },
  },
};

/** The facets each processed page in these tests returns: the shared type pills. */
const facets: ContentSourceProcessedPage['facets'] = [
  {
    key: 'type',
    options: [
      { value: 'event', label: 'Event', count: 1 },
      { value: 'listing', label: 'Listing', count: 1 },
      { value: 'news', label: 'News', count: 0 },
    ],
  },
];
/** The tab's first read with nothing chosen: no search, no filter, the default sort. */
const firstRead = { filters: {}, sortType: 'posted', limit: 30 };
/** Chooses filters as the shared bar does when a pill or a dropdown changes. */
function choose(wrapper: ReturnType<typeof mount>, filters: Record<string, readonly string[]>) {
  wrapper.getComponent({ name: 'ContentSourceFilterBar' }).vm.$emit('update:filters', filters);
}

function show(pages: ContentSourceProcessedPage[]) {
  const query = vi.fn(async () =>
    ResultExtensions.ok(pages.shift() ?? { items: [], matched: 0, total: 0, ignored: [], facets }),
  );
  session = sessionOf(query);
  const wrapper = mount(ContentSourceProcessedTab, {
    props: { source },
    global: { stubs: { ConsoleLink: LinkStub } },
  });
  wrappers.push(wrapper);
  return { wrapper, query };
}

describe('processed words', () => {
  it('writes an answer as model, cost, latency and prompt in one compact line', () => {
    expect(costText(300)).toBe('$0.0003');
    expect(costText(12_000)).toBe('$0.012');
    expect(costText(1_250_000)).toBe('$1.25');
    expect(costText(0)).toBe('$0');
    expect(costText(undefined)).toBeUndefined();
    expect(latencyText(850)).toBe('850ms');
    expect(latencyText(1840)).toBe('1.8s');
    expect(answerLine(runway.tags.answer)).toBe('haiku-5-5 · $0.0003 · 1.8s · 1.4k tok · p2');
    expect(answerLine(essay.tags.answer)).toBe('gpt-5-mini · p1');
    const now = new Date('2026-11-19T12:00:00Z');
    expect(provenanceLines(runway.tags, runway.extraction, now)).toEqual([
      'tags haiku-5-5 · $0.0003 · 1.8s · 1.4k tok · p2',
      'event haiku-5-5 · $0.0011 · 2.4s · 2.8k tok · p3',
      'answered 3 hours ago',
    ]);
    expect(provenanceLines(showroom.tags, showroom.extraction, now).at(-1)).toBe('answered 2 hours ago');
    expect(unsureFlags(runway.tags, runway.extraction)).toEqual([
      { field: 'timeframe', reason: 'unsure', proposed: 'upcoming' },
      { field: 'occurrences[0].ends', reason: 'the post states no end', proposed: '2026-11-23' },
    ]);
  });

  it('writes tokens as one short count, and names a model by its brand and label', () => {
    expect(tokenCount(186)).toBe('186');
    expect(tokenCount(1000)).toBe('1k');
    expect(tokenCount(1426)).toBe('1.4k');
    expect(tokenCount(12_400)).toBe('12k');
    expect(tokensText(runway.tags.answer)).toBe('1.4k tok');
    expect(tokensText({ outputTokens: 80, answeredAt: 'x' })).toBe('80 tok');
    expect(tokensText(essay.tags.answer)).toBeUndefined();
    expect(markLabel('anthropic', 'claude-haiku-5-5')).toBe('Claude Haiku 5.5');
    expect(markLabel('openai', 'gpt-5-mini')).toBe('OpenAI GPT-5 mini');
    expect(markLabel('google', 'gemini-2.5-flash')).toBe('Gemini 2.5 Flash');
    expect(markLabel('acme', 'zeta-1')).toBe('acme zeta-1');
    expect(markLabel(undefined, undefined)).toBe('Unknown provider');
  });

  it('builds the extraction rows: each field with its value, certainty, quotes and flags, stray flags apart', () => {
    const now = new Date('2026-11-19T00:00:00Z');
    const { rows, strayFlags } = extractionRows(
      {
        ...runway.extraction!,
        flags: [
          ...runway.extraction!.flags,
          { field: 'formatType', reason: 'value outside the list', proposed: 'gala' },
          { field: 'organizer', reason: 'unknown field' },
        ],
      },
      [
        { field: 'occurrences[0]', certaintyType: 'stated', quotes: ['Show on 21–23 November'] },
        { field: 'prices[0]', quotes: ["Tickets 150 000 so'm"] },
        { field: 'registration.deadline', value: '2026-11-10', quotes: ['register by 10 November'] },
      ],
      now,
    );
    expect(rows.map((row) => [row.key, row.label, row.value])).toEqual([
      ['name', 'Name', 'The Fashion Show Line · 2026'],
      ['occurrences[0]', 'Dates', '21–23 Nov'],
      ['place', 'Place', 'Youth Creativity Palace, Tashkent, UZ'],
      ['formatType', 'Format', 'runway'],
      ['accessType', 'Access', 'ticketed'],
      ['prices[0]', 'Price', '150,000 UZS entry'],
      ['registration.deadline', 'Registration deadline', '2026-11-10'],
    ]);
    const dates = rows[1]!;
    expect(dates.certainty).toBe('stated');
    expect(dates.quotes).toEqual(['Show on 21–23 November']);
    expect(dates.flags).toEqual([
      { field: 'occurrences[0].ends', reason: 'the post states no end', proposed: '2026-11-23' },
    ]);
    expect(rows[3]!.flags.map((flag) => flag.proposed)).toEqual(['gala']);
    expect(rows[5]!.quotes).toEqual(["Tickets 150 000 so'm"]);
    expect(rows[6]!.quotes).toEqual(['register by 10 November']);
    expect(strayFlags).toEqual([{ field: 'organizer', reason: 'unknown field' }]);
  });

  it('builds a listing’s rows with its rental terms from the evidence, and no rows for an unfinished pass', () => {
    const { rows } = extractionRows(flat.extraction!, [
      { field: 'price', quotes: ['500 USD per month'] },
      { field: 'rentalTerms.deposit', value: '500 USD', certaintyType: 'present', quotes: ['deposit 500 USD'] },
      { field: 'rentalTerms.utilities', certaintyType: 'absent', quotes: ['no utilities mentioned'] },
    ]);
    expect(rows.map((row) => [row.label, row.value])).toEqual([
      ['Offer', 'rent'],
      ['Property', 'Apartment'],
      ['Price', '500 USD/month'],
      ['Rooms', '2'],
      ['Area', '54 m²'],
      ['Location', 'Chilonzor, Tashkent'],
      ['Deposit', '500 USD'],
      ['Utilities', 'absent'],
    ]);
    expect(rows.find((row) => row.key === 'price')?.quotes).toEqual(['500 USD per month']);
    expect(rows.find((row) => row.key === 'rentalTerms.deposit')).toMatchObject({
      certainty: 'present',
      quotes: ['deposit 500 USD'],
    });
    const failed = extractionRows(showroom.extraction!, []);
    expect(failed.rows).toEqual([]);
    expect(certaintyTone('estimated')).toBe('warning');
    expect(certaintyTone('stated')).toBe('success');
    expect(certaintyTone(undefined)).toBe('neutral');
    expect(shortRunId('1b9d6bcd-bbfd-4b2d-9b5d-ab8dfbbd4bed')).toBe('1b9d6bcd');
    expect(shortRunId(undefined)).toBeUndefined();
    expect(tagFlagLabel('timeframe')).toBe('Timeframe');
    expect(tagFlagLabel('x.y')).toBe('x.y');
  });

  it('writes an answer, its figures and its tables in the language on the screen', async () => {
    await showConsoleLanguage(ConsoleLanguage.Russian);
    expect(answerLine(runway.tags.answer)).toBe(
      'haiku-5-5 · 0,0003\u00a0$ · 1,8\u00a0с · 1,4\u00a0тыс.\u00a0ток. · p2',
    );
    expect(provenanceLines(runway.tags, runway.extraction, new Date('2026-11-19T12:00:00Z')).at(-1)).toBe(
      'ответ: 3\u00a0часа назад',
    );
    expect([1, 2, 5].map(parkedWords)).toEqual([
      '1\u00a0попытка без успеха',
      '2\u00a0попытки без успеха',
      '5\u00a0попыток без успеха',
    ]);
    expect(OutcomeWords.succeeded).toBe('успешно');
    const { rows } = extractionRows(flat.extraction!, [
      { field: 'rentalTerms.utilities', certaintyType: 'absent', quotes: [] },
    ]);
    expect(rows.map((row) => [row.label, row.value]).slice(0, 1)).toEqual([['Тип сделки', 'аренда']]);
    expect(rows.at(-1)).toMatchObject({ label: 'Коммунальные услуги', value: 'нет' });

    await showConsoleLanguage(ConsoleLanguage.Uzbek);
    expect(tokensText(runway.tags.answer)).toBe('1,4\u00a0ming\u00a0token');
    expect(markLabel(undefined, undefined)).toBe("Noma'lum provayder");
  });

  it('summarizes an event extraction in a few lines', () => {
    const now = new Date('2026-11-19T00:00:00Z');
    expect(eventLines(runway.extraction!.event!, now).map((line) => line.text)).toEqual([
      'The Fashion Show Line · 2026',
      '21–23 Nov · stated',
      'Youth Creativity Palace, Tashkent, UZ',
      'runway · ticketed · 150,000 UZS entry',
    ]);
  });
});

describe('processed tab', () => {
  it('shows the processed title, type, extraction summary and answering brand in the gallery', async () => {
    const { wrapper, query } = show([{ items: [runway, essay], matched: 2, total: 2, ignored: [], facets }]);
    await flushPromises();

    expect(query).toHaveBeenCalledWith('afisha', firstRead, expect.any(AbortSignal));
    expect(wrapper.text()).not.toContain('processed posts');
    const card = wrapper.get('article:first-child');
    expect(card.get('header [data-processed-link]').text()).toBe(runway.tags.about);
    expect(card.get('[data-post-language]').text()).toBe('ru');
    expect(card.text()).not.toContain(runway.title);
    expect(card.text()).not.toContain('Relevant');
    expect(card.find('ul[aria-label="Tags"]').exists()).toBe(false);
    expect(card.get('[aria-label="Event extraction"]').text()).toContain('announcement');
    expect(card.get('[data-line="place"]').text()).toBe('Youth Creativity Palace, Tashkent, UZ');
    expect(card.get('[data-line="terms"]').text()).toContain('150,000 UZS');
    const kind = card.get('[data-line="terms"] svg');
    expect(hasIcon(wrapper, kind.element, eventKindIcons.runway)).toBe(true);
    expect(kind.attributes('aria-hidden')).toBe('true');
    const mark = card.get('header [role="img"][aria-label="Claude Haiku 5.5"]');
    expect(mark.get('[data-ai-brand]').attributes('data-ai-brand')).toBe('claude');
    expect(card.find('footer').exists()).toBe(false);
    const unsure = card.get('[aria-label="Event extraction"] [aria-label^="2 unsure"]');
    expect(unsure.attributes('aria-label')).toBe('2 unsure: timeframe, occurrences[0].ends');
    expect(unsure.text()).toBe('? 2 unsure');
    expect(JSON.parse(card.get('a[data-to]').attributes('data-to')!)).toEqual({
      kind: 'source',
      id: 'afisha',
      processed: 'runway',
    });
    const other = wrapper.get('article:nth-child(2)');
    expect(other.get('header [data-ai-brand]').attributes('data-ai-brand')).toBe('openai');
    expect(other.text()).toContain('other post');
    expect(other.find('[aria-label="Event extraction"]').exists()).toBe(false);
  });

  /** The summary's count as a wide container reads it; the compact `1 / 8` sits beside it, hidden by a query. */
  const countOf = (wrapper: ReturnType<typeof mount>) =>
    wrapper.get('[data-filter-summary-count] > span > span').text();

  it('renders the Posts tab’s filter bar, ending in the summary that counts every processed post at rest', async () => {
    const { wrapper } = show([{ items: [runway, essay], matched: 2, total: 2, ignored: [], facets }]);
    await flushPromises();
    const bar = wrapper.get('[data-source-filter-bar]');
    const filters = bar.get('[role="group"][aria-label="Filter processed posts"]');
    const summary = filters.get('[data-filter-summary]');
    expect(filters.element.lastElementChild?.lastElementChild).toBe(summary.element);
    expect(filters.find('input[aria-label="Search processed posts"]').exists()).toBe(true);
    expect(filters.findAll('[data-filter-option]').map((pill) => pill.attributes('data-filter-option'))).toEqual([
      'event',
      'listing',
      'news',
      'posted',
      'collected',
      'deleted',
    ]);
    expect(countOf(wrapper)).toBe('2 of 2');
    expect(summary.get('[data-filter-summary-clear]').attributes('disabled')).toBeDefined();
    // The advanced panel (section, language, availability) opens from the summary's filters button.
    expect(summary.find('[data-filter-summary-filters]').exists()).toBe(true);
    expect(wrapper.findAll('button').some((button) => button.text() === 'Clear filters')).toBe(false);
  });

  it('counts the match against the query’s total, holds a placeholder while it reloads, and clears the filters', async () => {
    let finish!: (page: ContentSourceProcessedPage) => void;
    const query = vi
      .fn()
      .mockResolvedValueOnce(ResultExtensions.ok({ items: [runway, essay], matched: 8, total: 8, ignored: [], facets }))
      .mockImplementationOnce(() => new Promise((resolve) => (finish = (page) => resolve(ResultExtensions.ok(page)))))
      .mockResolvedValueOnce(
        ResultExtensions.ok({ items: [runway, essay], matched: 8, total: 8, ignored: [], facets }),
      );
    session = sessionOf(query);
    const wrapper = mount(ContentSourceProcessedTab, {
      props: { source },
      global: { stubs: { ConsoleLink: LinkStub } },
    });
    wrappers.push(wrapper);
    await flushPromises();
    expect(countOf(wrapper)).toBe('8 of 8');

    await wrapper.get('[data-filter-option="event"]').trigger('click');
    await nextTick();
    expect(query.mock.calls.at(-1)?.[1]).toMatchObject({ filters: { type: ['event'] } });
    expect(wrapper.get('[data-filter-summary-count]').attributes('aria-busy')).toBe('true');
    finish({ items: [runway], matched: 1, total: 8, ignored: [], facets });
    await flushPromises();
    expect(countOf(wrapper)).toBe('1 of 8');

    await wrapper.get('[data-filter-summary-clear]').trigger('click');
    await flushPromises();
    expect(query.mock.calls.at(-1)?.[1]).toMatchObject({ filters: {}, sortType: 'posted' });
    expect(countOf(wrapper)).toBe('8 of 8');
  });

  it('counts against the overview’s processed count until the first page lands, then the query’s total', async () => {
    let finish!: (page: ContentSourceProcessedPage) => void;
    const query = vi
      .fn()
      .mockImplementationOnce(() => new Promise((resolve) => (finish = (page) => resolve(ResultExtensions.ok(page)))))
      .mockResolvedValue(ResultExtensions.ok({ items: [runway], matched: 1, total: 5, ignored: [], facets }));
    session = sessionOf(query);
    const wrapper = mount(ContentSourceProcessedTab, {
      props: { source },
      global: { stubs: { ConsoleLink: LinkStub } },
    });
    wrappers.push(wrapper);
    await flushPromises();
    expect(wrapper.getComponent({ name: 'FilterSummary' }).props('total')).toBe(8);
    finish({ items: [runway, essay], matched: 2, total: 5, ignored: [], facets });
    await flushPromises();
    expect(countOf(wrapper)).toBe('2 of 5');
    choose(wrapper, { type: ['event'] });
    await flushPromises();
    expect(countOf(wrapper)).toBe('1 of 5');
  });

  /** Mounts the tab over a read that answers by the cursor it is asked for: `pages[cursor ?? '']`. */
  function paged(
    pages: Record<string, () => ReturnType<typeof ResultExtensions.ok> | ReturnType<typeof ResultExtensions.fail>>,
  ) {
    const query = vi.fn(async (_contentSourceId: string, request: ContentSourceProcessedQuery) =>
      pages[request.cursor ?? '']!(),
    );
    session = sessionOf(query);
    const wrapper = mount(ContentSourceProcessedTab, {
      props: { source },
      global: { stubs: { ConsoleLink: LinkStub } },
    });
    wrappers.push(wrapper);
    return { wrapper, query };
  }
  const button = (wrapper: ReturnType<typeof mount>, text: string) =>
    wrapper.findAll('button').find((item) => item.text() === text);
  const titles = (wrapper: ReturnType<typeof mount>) =>
    wrapper.findAll('article [data-processed-link]').map((link) => link.text());
  /** `gated`: Show more is on show; `automatic`: the list loads on, its button kept for a screen reader alone. */
  const loadingOf = (wrapper: ReturnType<typeof mount>) =>
    wrapper.findComponent(LoadMoreButton).props('loader').state.value;

  it('asks the SDK for a grid of 30 to 90 cards a page, keyed by post, each card an item of the window', async () => {
    const { wrapper, query } = show([{ items: [runway, essay], matched: 2, total: 2, ignored: [], facets }]);
    await flushPromises();
    expect(loadMoreOptions()).toMatchObject({ pageSizes: { minimum: 30, maximum: 90 }, layout: 'grid' });
    expect(loadMoreOptions().key(runway)).toBe('runway');
    expect(query).toHaveBeenCalledWith('afisha', firstRead, expect.any(AbortSignal));
    const cards = wrapper.findAll('[data-load-more-index]');
    expect(cards.map((card) => [card.element.tagName, card.attributes('data-load-more-index')])).toEqual([
      ['ARTICLE', '0'],
      ['ARTICLE', '1'],
    ]);
    expect(cards[0]!.element.parentElement).toBe(cards[1]!.element.parentElement);
  });

  it('holds card stand-ins while the first page loads, then the empty copy, and its filtered form', async () => {
    let finish!: (page: ContentSourceProcessedPage) => void;
    const query = vi
      .fn()
      .mockImplementationOnce(() => new Promise((resolve) => (finish = (page) => resolve(ResultExtensions.ok(page)))))
      .mockResolvedValue(ResultExtensions.ok({ items: [], matched: 0, total: 0, ignored: [], facets }));
    session = sessionOf(query);
    const wrapper = mount(ContentSourceProcessedTab, {
      props: { source },
      global: { stubs: { ConsoleLink: LinkStub } },
    });
    wrappers.push(wrapper);
    await flushPromises();
    const standIns = wrapper.findAll('[data-load-more-index]');
    expect(standIns).toHaveLength(30);
    expect(standIns.every((item) => item.attributes('aria-hidden') === 'true')).toBe(true);
    expect(wrapper.find('article').exists()).toBe(false);

    finish({ items: [], matched: 0, total: 0, ignored: [], facets });
    await flushPromises();
    expect(wrapper.text()).toContain('No processed posts yet');
    expect(wrapper.text()).toContain('Posts appear here once tags are ready.');
    expect(wrapper.find('[data-load-more-index]').exists()).toBe(false);

    choose(wrapper, { type: ['listing'] });
    await flushPromises();
    expect(wrapper.text()).toContain('No processed post matches');
    expect(wrapper.text()).not.toContain('Posts appear here once tags are ready.');
  });

  it('reads the search, filters and sort on the server, and pages the grid on with the cursor behind Show more', async () => {
    const { wrapper, query } = paged({
      '': () => ResultExtensions.ok({ items: [runway], nextCursor: 'more', matched: 2, total: 2, ignored: [], facets }),
      more: () => ResultExtensions.ok({ items: [essay], matched: 2, total: 2, ignored: [], facets }),
    });
    await flushPromises();
    const asked = {
      search: 'runway',
      filters: { type: ['event'], language: ['ru'] },
      sortType: 'collected',
      limit: 30,
    };
    choose(wrapper, asked.filters);
    await wrapper.get('[data-filter-option="collected"]').trigger('click');
    await wrapper.get('input[aria-label="Search processed posts"]').setValue('runway');
    await vi.waitFor(() => expect(query).toHaveBeenLastCalledWith('afisha', asked, expect.any(AbortSignal)));
    await flushPromises();
    expect(titles(wrapper)).toEqual([runway.tags.about]);
    expect(loadingOf(wrapper)).toBe('gated');

    await button(wrapper, 'Show more')!.trigger('click');
    await flushPromises();
    expect(query).toHaveBeenLastCalledWith('afisha', { ...asked, cursor: 'more' }, expect.any(AbortSignal));
    expect(titles(wrapper)).toEqual([runway.tags.about, 'Untitled processed post']);
    expect(button(wrapper, 'Show more')).toBeUndefined();
    expect(wrapper.text()).toContain('All 2 posts loaded');
  });

  it('stays automatic after one Show more when a filter changes: the next first page asks no press', async () => {
    const { wrapper } = paged({
      '': () => ResultExtensions.ok({ items: [runway], nextCursor: 'more', matched: 3, total: 3, ignored: [], facets }),
      more: () =>
        ResultExtensions.ok({ items: [essay], nextCursor: 'last', matched: 3, total: 3, ignored: [], facets }),
      last: () => ResultExtensions.ok({ items: [flat], matched: 3, total: 3, ignored: [], facets }),
    });
    await flushPromises();
    await button(wrapper, 'Show more')!.trigger('click');
    await flushPromises();
    expect(titles(wrapper)).toHaveLength(2);

    choose(wrapper, { availability: ['live'] });
    await flushPromises();
    expect(titles(wrapper)[0]).toBe(runway.tags.about);
    const kept = button(wrapper, 'Show more');
    expect(kept).toBeDefined();
    // Automatic: the SDK button stays for a screen reader alone.
    expect(loadingOf(wrapper)).toBe('automatic');
  });

  it('tells the console toast of a failed next page once, keeps the cards and offers Show more again', async () => {
    let failing = true;
    const { wrapper } = paged({
      '': () => ResultExtensions.ok({ items: [runway], nextCursor: 'more', matched: 2, total: 2, ignored: [], facets }),
      more: () =>
        failing
          ? ResultExtensions.fail({ kind: 'offline' })
          : ResultExtensions.ok({ items: [essay], matched: 2, total: 2, ignored: [], facets }),
    });
    await flushPromises();
    await button(wrapper, 'Show more')!.trigger('click');
    await flushPromises();
    expect(session.reportReadFailure).toHaveBeenCalledTimes(1);
    expect(session.reportReadFailure).toHaveBeenCalledWith('Could not load more processed posts.', { kind: 'offline' });
    expect(titles(wrapper)).toEqual([runway.tags.about]);
    expect(wrapper.text()).not.toContain('Could not load');
    expect(button(wrapper, 'Show more')).toBeDefined();
    expect(loadingOf(wrapper)).toBe('gated');

    failing = false;
    await button(wrapper, 'Show more')!.trigger('click');
    await flushPromises();
    expect(titles(wrapper)).toEqual([runway.tags.about, 'Untitled processed post']);
    expect(session.reportReadFailure).toHaveBeenCalledTimes(1);
  });

  it('settles a failed first load into plain copy and a toast, and Retry reads again', async () => {
    const query = vi
      .fn()
      .mockResolvedValueOnce(ResultExtensions.fail({ kind: 'offline' }))
      .mockResolvedValueOnce(ResultExtensions.ok({ items: [], matched: 0, total: 0, ignored: [], facets }));
    session = sessionOf(query);
    const wrapper = mount(ContentSourceProcessedTab, {
      props: { source },
      global: { stubs: { ConsoleLink: LinkStub } },
    });
    wrappers.push(wrapper);
    await flushPromises();
    expect(wrapper.text()).toContain('Could not load processed posts');
    expect(session.reportReadFailure).toHaveBeenCalledWith('Could not load processed posts.', { kind: 'offline' });
    await button(wrapper, 'Retry')!.trigger('click');
    await flushPromises();
    expect(wrapper.text()).toContain('No processed posts yet');
    expect(wrapper.text()).not.toContain('Could not load processed posts');
  });

  it('reads the head again on Refresh and when the browser tab regains focus, and never polls', async () => {
    const interval = vi.spyOn(globalThis, 'setInterval');
    const { wrapper, query } = show([
      { items: [runway], matched: 1, total: 1, ignored: [], facets },
      { items: [essay, runway], matched: 2, total: 2, ignored: [], facets },
      { items: [flat, essay, runway], matched: 3, total: 3, ignored: [], facets },
    ]);
    await flushPromises();
    expect(query).toHaveBeenCalledTimes(1);

    document.dispatchEvent(new Event('visibilitychange'));
    await flushPromises();
    expect(query).toHaveBeenCalledTimes(2);
    expect(query).toHaveBeenLastCalledWith('afisha', firstRead, expect.any(AbortSignal));
    expect(titles(wrapper)).toEqual(['Untitled processed post', runway.tags.about]);

    const refresh = wrapper.get('[data-filter-summary] button[aria-label="Refresh processed"]');
    expect(wrapper.findAll('button').some((item) => item.text() === 'Refresh processed')).toBe(false);
    expect(refresh.text()).toBe('');
    await refresh.trigger('click');
    await flushPromises();
    expect(query).toHaveBeenCalledTimes(3);
    expect(titles(wrapper)).toHaveLength(3);
    expect(interval).not.toHaveBeenCalled();
    interval.mockRestore();
  });
});

describe('processed card', () => {
  const card = (post: ContentSourceProcessedPostModel, extra: Record<string, unknown> = {}) => {
    session = {} as unknown as ScfdConsole;
    const wrapper = mount(ProcessedPostCard, {
      props: { source, post, ...extra },
      global: { stubs: { ConsoleLink: LinkStub } },
    });
    wrappers.push(wrapper);
    return wrapper;
  };

  it.each(['trade-fair', 'market', 'exhibition', 'competition', 'festival', 'conference', 'other'] as const)(
    'shows the custom icon for the %s event format',
    (formatType) => {
      const extraction = runway.extraction!;
      const wrapper = card({ ...runway, extraction: { ...extraction, event: { ...extraction.event!, formatType } } });

      const glyph = wrapper.get('[data-line="terms"] svg');
      expect(hasIcon(wrapper, glyph.element, eventKindIcons[formatType])).toBe(true);
      expect(glyph.attributes('aria-hidden')).toBe('true');
    },
  );

  it('puts the processed title over the image', () => {
    const wrapper = card(runway);
    const header = wrapper.get('header');
    expect(header.get('img').attributes('src')).toBe('https://www.afisha.uz/media/runway.jpg');
    expect(header.get('img').attributes('alt')).toBe('');
    const badges = header.get('ul[aria-label="Processed post badges"]');
    const kind = badges.get('li:first-child [data-pill-label]');
    expect(kind.text()).toBe('event');
    expect(badges.get('li:first-child [data-variant]').attributes('data-variant')).toBe(InertPillVariant.Tint);
    const pills = badges.findAll('[data-variant]:not(svg):not([data-provider-pill])');
    expect(pills.map((pill) => pill.text())).toEqual(['event', 'ru']);
    for (const pill of pills) expect(pill.attributes('data-variant')).toBe(InertPillVariant.Tint);
    expect(header.find('[data-variant="glassSuccess"]').exists()).toBe(false);
    expect(header.get('a[data-to]').text()).toBe(runway.tags.about);
    expect(header.find('[data-media-fade]').exists()).toBe(true);
    expect(wrapper.find('[data-read-method]').exists()).toBe(false);
  });

  it('shows the section rule on a rule-only listing and the model once extraction answers', () => {
    const listing: ContentSourceProcessedPostModel = {
      ...runway,
      title: 'Two-room Tashkent apartment',
      tags: {
        ...runway.tags,
        subjectType: 'listing',
        about: undefined,
        titleEn: undefined,
        flags: [],
        answer: { rule: 'section-implied@1', answeredAt: runway.tags.answer.answeredAt },
      },
      extraction: undefined,
    };
    const ruleCard = card(listing);
    expect(ruleCard.get('[data-processed-link]').text()).toBe('');
    expect(ruleCard.get('[data-processed-link]').attributes('aria-label')).toBe(listing.title);
    const mark = ruleCard.get('[role="img"][aria-label="Section rule"]');
    expect(mark.find('[data-ai-brand]').exists()).toBe(false);
    expect(ruleCard.getComponent(ProviderMark).props('lines')[0]).toBe('tags Section rule');

    const extracted = card({
      ...listing,
      extraction: {
        useCaseType: 'extract-listing',
        status: 'done',
        isParked: false,
        failureCount: 0,
        flags: [],
        listing: { offerType: 'rent', price: { amount: 500, currency: 'USD', label: 'month' }, rooms: 2 },
        answer: { model: 'claude-haiku-5-5', answeredAt: listing.tags.answer.answeredAt },
      },
    });
    expect(extracted.find('[role="img"][aria-label="Claude Haiku 5.5"]').exists()).toBe(true);
    expect(extracted.get('header [data-listing-preview] [data-listing-price]').attributes('title')).toBe(
      '500 USD / month',
    );
  });

  it('says on a card which pass was given up, of a post, an extraction or a listing', () => {
    const parked = { isParked: true, failureCount: 12 } as const;
    const failed = { ...parked, status: 'failed', errorType: 'badRequest' } as const;
    const words = 'Gave up after 12 tries';

    const tagged = card({ ...essay, tags: { ...essay.tags, ...parked } });
    expect(tagged.get('[aria-label="Tagging"] [data-parked="post-tags"]').text()).toBe(words);

    const event = card({ ...showroom, extraction: { ...showroom.extraction!, ...failed } });
    expect(event.get('[aria-label="Event extraction"] [data-parked="extract-event"]').text()).toBe(words);
    expect(event.text()).toContain('badRequest');

    const listing = card({ ...flat, extraction: { ...flat.extraction!, ...failed, listing: undefined } });
    expect(listing.get('header [data-parked="extract-listing"]').text()).toBe(words);
    expect(listing.get('header ul').text()).not.toContain('failed');
    expect(card(flat).find('[data-parked]').exists()).toBe(false);
  });

  it('falls back to a source-icon tile for a post without an image, or one whose image fails', async () => {
    const wrapper = card(essay);
    const header = wrapper.get('header');
    expect(header.find('img').exists()).toBe(false);
    expect(header.find('[data-read-method="site"]').exists()).toBe(true);
    expect(header.get('ul[aria-label="Processed post badges"] li:first-child').text()).toBe('other post');
    expect(header.get('[data-processed-link]').text()).toBe('Untitled processed post');
    expect(header.get('[data-processed-link]').text()).not.toBe(essay.title);

    const failing = card(runway);
    await failing.get('header img').trigger('error');
    expect(failing.find('header img').exists()).toBe(false);
  });

  it('keeps the darker pills of a card with no photo until its photo has loaded, and when it fails', async () => {
    const isPictured = (wrapper: ReturnType<typeof card>) =>
      wrapper.get('header').attributes('data-pictured') !== undefined;
    expect(isPictured(card(essay))).toBe(false);

    const pictured = card(runway);
    expect(isPictured(pictured)).toBe(false);
    await pictured.get('header img').trigger('load');
    expect(isPictured(pictured)).toBe(true);

    const failing = card(runway);
    await failing.get('header img').trigger('error');
    expect(isPictured(failing)).toBe(false);
  });

  it('shows a post removed from its source', () => {
    const gone = card(mystery);
    expect(gone.get('[data-post-removed]').text()).toBe('removed');
  });

  it('opens the original from the Posts card’s glass ↗ button top right, only for a safe web address', async () => {
    const wrapper = card(runway);
    const open = wrapper.get('header a[target="_blank"]');
    expect(open.attributes('href')).toBe('https://www.afisha.uz/ru/fashion/1');
    expect(open.attributes('rel')).toBe('noopener noreferrer');
    expect(open.attributes('aria-label')).toBe('Open the original post');
    expect(hasIcon(wrapper, open.element, ArrowUpRight)).toBe(true);
    await open.trigger('focus');
    await vi.waitFor(() => {
      expect(document.body.textContent).toContain('Open the original');
    });
    const suspect = card({ ...runway, status: 'suspect' });
    await suspect.get('header a[target="_blank"]').trigger('focus');
    await vi.waitFor(() => {
      expect(document.body.textContent).toContain('could not confirm it is still there');
    });

    for (const url of [undefined, 'javascript:alert(1)', 'ftp://files.example/a', 'https://user:pw@www.afisha.uz/a'])
      expect(
        card({ ...runway, url })
          .find('header a[target="_blank"]')
          .exists(),
      ).toBe(false);
    expect(
      card({ ...runway, status: 'gone' })
        .find('header a[target="_blank"]')
        .exists(),
    ).toBe(false);
  });

  it('puts the AI provider mark last in the top pill row as a round tint pill, no longer top right', () => {
    const wrapper = card(runway);
    const row = wrapper.get('ul[aria-label="Processed post badges"]');
    const mark = row.findAll('li').at(-1)!.get('[data-provider-pill]');
    expect(mark.attributes('aria-label')).toBe('Claude Haiku 5.5');
    expect(mark.attributes('data-variant')).toBe(InertPillVariant.Tint);
    expect(mark.get('[data-ai-brand]').attributes('data-ai-brand')).toBe('claude');
    expect(wrapper.findAll('[role="img"][aria-label="Claude Haiku 5.5"]')).toHaveLength(1);
    expect(card(essay).get('[data-provider-pill]').attributes('data-variant')).toBe(InertPillVariant.Tint);
    expect(row.findAll('li')).toHaveLength(3);
  });

  it('keeps the pass-by-pass hover on the provider pill: each pass with its model, cost, time and tokens', async () => {
    const wrapper = card(runway);
    await wrapper.get('[data-provider-pill]').trigger('focus');
    await vi.waitFor(() => {
      expect(document.body.textContent).toContain('tags haiku-5-5 · $0.0003 · 1.8s · 1.4k tok · p2');
    });
    expect(document.body.textContent).toContain('event haiku-5-5 · $0.0011 · 2.4s · 2.8k tok · p3');
    expect(document.body.textContent).toMatch(/answered .+ ago/);
  });

  it('names a rate per square meter on a listing card, never as a total', () => {
    const answer = flat.extraction!.listing!;
    const listing = { ...answer, price: { ...answer.price!, amount: 10, basisType: 'per-square-meter' } };
    const rate = card({ ...flat, extraction: { ...flat.extraction!, listing } });
    expect(rate.get('[data-listing-price]').attributes('title')).toBe('10 USD / m² / month');
  });

  it('keeps event roles in the summary and shows listing facts on the cover', () => {
    const event = card(runway).get('[aria-label="Event extraction"] p');
    expect(event.get('span').text()).toBe('announcement');
    expect(event.text()).not.toMatch(/Event|done/);
    const listing = card(flat);
    expect(listing.find('[aria-label="Listing extraction"]').exists()).toBe(false);
    expect(listing.get('header [data-listing-offer]').text()).toBe('for rent');
    const facts = listing.get('header [data-listing-preview]');
    expect(facts.get('[data-listing-price]').attributes('title')).toBe('500 USD / month');
    expect(facts.text()).toContain('Floor 3 of 9');
    const failed = card(showroom).get('[aria-label="Event extraction"] p');
    expect(failed.get(`[data-variant="${InertPillVariant.Warning}"]`).text()).toBe('failed');
    expect(failed.text()).toContain('answerInvalid');
    expect(failed.text()).not.toMatch(/Event|done/);
    const bare = card({
      ...runway,
      tags: { ...runway.tags, flags: [] },
      extraction: { ...runway.extraction!, roleType: undefined, event: undefined, flags: [] },
    });
    expect(bare.find('[aria-label="Event extraction"]').exists()).toBe(false);
  });

  it('tints a listing cover’s pills by where they sit: tint on the photo, frost on the blurred panel', () => {
    const header = card({ ...flat, imageUrl: 'https://olx.example/flat.jpg', status: 'gone' }).get('header');
    const offer = header.get('ul[aria-label="Processed post badges"] [data-listing-offer]');
    expect(offer.attributes('data-variant')).toBe(InertPillVariant.Tint);
    const facts = header.get('[data-listing-preview]').findAll('[data-variant]:not(svg)');
    expect(facts.map((pill) => pill.attributes('title'))).toContain('500 USD / month');
    const metadata = header.get('[data-post-metadata]').findAll('[data-variant]:not(svg)');
    expect(metadata.map((pill) => pill.attributes('data-post-age') ?? pill.text())).toEqual(['collected', 'removed']);
    for (const pill of [...facts, ...metadata]) expect(pill.attributes('data-variant')).toBe(InertPillVariant.Frost);
  });

  it('keeps the dark panel and frost date pills on a card whose image is missing or fails to load', async () => {
    const failing = card(runway);
    await failing.get('header img').trigger('error');
    for (const wrapper of [card(essay), failing]) {
      const header = wrapper.get('header');
      expect(header.find('[data-post-image]').exists()).toBe(false);
      expect(header.find('[data-media-fade]').exists()).toBe(true);
      const ages = header.get('[data-post-metadata]').findAll('[data-post-age]');
      expect(ages.length).toBeGreaterThan(0);
      for (const pill of ages) expect(pill.attributes('data-variant')).toBe(InertPillVariant.Frost);
    }
  });

  it('puts Yandex and Google links after the place line, searching the full place text, and none without a place', () => {
    const place = 'Youth Creativity Palace, Tashkent, UZ';
    const wrapper = card(runway);
    const links = wrapper.findAll('[data-line="place"] a[data-map-provider]');
    expect(links.map((link) => link.attributes('data-map-provider'))).toEqual(['yandex', 'google']);
    for (const link of links) expect(link.attributes('href')).toContain(encodeURIComponent(place));
    const clicked = vi.fn();
    wrapper.element.addEventListener('click', clicked);
    links[0]!.element.addEventListener('click', (event) => event.preventDefault());
    links[0]!.trigger('click');
    expect(clicked).not.toHaveBeenCalled();
    const bare = card({
      ...runway,
      extraction: {
        ...runway.extraction!,
        event: { ...runway.extraction!.event!, venue: undefined, city: undefined, country: undefined },
      },
    });
    expect(bare.find('[data-map-provider]').exists()).toBe(false);
  });

  it('opens the processed post’s page from its one title link', () => {
    const wrapper = card(runway);
    const link = wrapper.get('a[data-processed-link]');
    expect(JSON.parse(link.attributes('data-to')!)).toEqual({ kind: 'source', id: 'afisha', processed: 'runway' });
    expect(link.text()).toBe(runway.tags.about);
    expect(wrapper.findAll('a[data-to]')).toHaveLength(1);
    expect(JSON.parse(card(flat).get('a[data-processed-link]').attributes('data-to')!)).toMatchObject({
      processed: 'flat',
    });
  });

  it('shows the two post ages beneath the title and the event date in the extraction', () => {
    const extraction = runway.extraction!;
    const now = Date.now();
    const postedAt = new Date(now - 16 * 60 * 60_000).toISOString();
    const firstSeenAt = new Date(now - 8 * 60 * 60_000).toISOString();
    const wrapper = card({
      ...runway,
      postedAt,
      firstSeenAt,
      extraction: { ...extraction, event: { ...extraction.event!, languages: ['uz', 'en'] } },
    });
    const pills = wrapper.get('ul[aria-label="Processed post badges"]');
    expect(pills.findAll('li').map((item) => item.text())).toEqual(['event', 'ru', '']);
    expect(pills.get('[data-post-language]').attributes('aria-label')).toBe('Russian');
    const metadata = wrapper.get('[data-post-metadata]');
    const [posted, collected] = metadata.findAll('[data-post-age]');
    expect(posted!.text()).toBe('16 h');
    expect(posted!.attributes('aria-label')).toBe('Posted 16 hours ago');
    expect(posted!.get('time').attributes('datetime')).toBe(postedAt);
    expect(hasIcon(wrapper, posted!.element, Megaphone)).toBe(true);
    expect(collected!.text()).toBe('8 h');
    expect(collected!.attributes('aria-label')).toBe('Collected 8 hours ago');
    expect(collected!.get('time').attributes('datetime')).toBe(firstSeenAt);
    expect(hasIcon(wrapper, collected!.element, ZoomIn)).toBe(true);
    expect(metadata.find('[data-post-language]').exists()).toBe(false);
    expect(hasIcon(wrapper, wrapper.get('[data-line="dates"]').element, Calendar)).toBe(true);
    expect(wrapper.get('[data-line="languages"]').text()).toBe('Event language · Uzbek, English');
    expect(card(showroom).get('[data-post-language]').text()).toBe('uz');
    expect(card(essay).find('[data-post-language]').exists()).toBe(false);
    expect(card(essay).find('[data-post-age="posted"]').exists()).toBe(false);
    expect(
      card({ ...essay, language: 'und' })
        .find('[data-post-language]')
        .exists(),
    ).toBe(false);
    expect(card(runway).find('[data-line="languages"]').exists()).toBe(false);
  });

  it('shows only the extraction summary below the media and omits the body for a tag-only post', () => {
    const wrapper = card(runway);
    const body = wrapper.get('[aria-label="Event extraction"]');
    expect([...wrapper.element.children]).toEqual([wrapper.get('header').element, body.element]);
    expect(wrapper.find('ul[aria-label="Tags"]').exists()).toBe(false);
    expect(wrapper.text()).not.toContain('#fashion-show');
    expect(body.text()).not.toContain(runway.tags.about);
    expect(card(essay).element.children).toHaveLength(1);
  });

  it('puts a tagging failure in the media pills and an extraction failure in the body', async () => {
    const failed = card(mystery);
    const pill = failed.get('header li:first-child [tabindex="0"]');
    expect(pill.text()).toBe('tagging failed');
    await pill.trigger('focus');
    await vi.waitFor(() => {
      expect(document.body.textContent).toContain('Tagging failed · providerUnavailable');
    });
    expect(failed.element.children).toHaveLength(1);
    const wrapper = card(showroom);
    const panel = wrapper.get('[aria-label="Event extraction"]');
    expect(panel.get(`[data-variant="${InertPillVariant.Warning}"]`).text()).toBe('failed');
    expect(panel.text()).toContain('answerInvalid');
    expect(panel.find('[data-line]').exists()).toBe(false);
  });

  it('explains other posts and shows each unsure field with its reason and proposal', async () => {
    const other = card(essay).get('header li:first-child [tabindex="0"]');
    await other.trigger('focus');
    await vi.waitFor(() => {
      expect(document.body.textContent).toContain('The tagging pass found no event or listing in this post.');
    });
    const wrapper = card(runway);
    const unsure = wrapper.get('[aria-label="Event extraction"] [aria-label^="2 unsure"]');
    await unsure.trigger('focus');
    await vi.waitFor(() => {
      expect(document.body.textContent).toContain('the post states no end → 2026-11-23');
    });
    expect(document.body.textContent).toContain('timeframe');
  });

  it('draws the brand of each provider: Claude, OpenAI, Gemini, and a neutral chip for an unknown one', () => {
    const brands = [runway, essay, showroom, mystery].map((post) =>
      card(post).get('header [data-ai-brand]').attributes('data-ai-brand'),
    );
    expect(brands).toEqual(['claude', 'openai', 'gemini', 'unknown']);
    expect(card(mystery).get('header [role="img"]').attributes('aria-label')).toBe('acme zeta-1');
  });

  it('keeps the AI stats out of the card body: no footer and no per-pass text', () => {
    for (const post of [runway, essay, showroom, mystery]) {
      const wrapper = card(post);
      expect(wrapper.find('footer').exists()).toBe(false);
      expect(wrapper.findAll('time').map((time) => time.attributes('datetime'))).toEqual(
        [post.postedAt, post.firstSeenAt].filter(Boolean),
      );
      expect(wrapper.find('[data-pass]').exists()).toBe(false);
      expect(wrapper.text()).not.toMatch(/\$0\.|\btok\b|\d(\.\d)?m?s\b|Claude Haiku|answered/);
    }
    expect(card(runway).findAll('[data-ai-brand]')).toHaveLength(1);
  });

  it('hands the provider mark each pass with its cost, time and tokens, and when it answered', () => {
    const lines = card(runway).getComponent(ProviderMark).props('lines');
    expect(lines.slice(0, 2)).toEqual([
      'tags haiku-5-5 · $0.0003 · 1.8s · 1.4k tok · p2',
      'event haiku-5-5 · $0.0011 · 2.4s · 2.8k tok · p3',
    ]);
    expect(lines).toHaveLength(3);
    expect(lines[2]).toMatch(/^answered .+ ago$/);
    expect(card(showroom).getComponent(ProviderMark).props('lines')).toHaveLength(3);
    expect(card(essay).getComponent(ProviderMark).props('lines')[0]).toBe('tags gpt-5-mini · p1');
  });

  it('shows the answered time and every pass in the mark tooltip on hover or focus', async () => {
    const wrapper = card(runway);
    await wrapper.get('header [role="img"][aria-label="Claude Haiku 5.5"]').trigger('focus');
    await vi.waitFor(() => {
      expect(document.body.textContent).toContain('event haiku-5-5 · $0.0011 · 2.4s · 2.8k tok · p3');
    });
    expect(document.body.textContent).toContain('tags haiku-5-5 · $0.0003 · 1.8s · 1.4k tok · p2');
    expect(document.body.textContent).toMatch(/answered .+ ago/);
  });

  it('keeps the unsure pill, with its flags, at the end of the extraction summary top row', () => {
    const wrapper = card(runway);
    const row = wrapper.get('[aria-label="Event extraction"] p');
    expect(row.get('[aria-label^="2 unsure"]').text()).toBe('? 2 unsure');
    expect(card(essay).find('[aria-label*="unsure"]').exists()).toBe(false);
    expect(card(showroom).find('[aria-label*="unsure"]').exists()).toBe(false);
  });

  it('names an unsure field in the language on the screen and keeps a path as it is', async () => {
    await showConsoleLanguage(ConsoleLanguage.Russian);
    const unsure = card(runway).get('[role="img"][aria-label*="occurrences"]');
    expect(unsure.attributes('aria-label')).toBe('2\u00a0сомнения: Когда, occurrences[0].ends');
  });

  it('puts the complete multi-year event date on a wrapping line', () => {
    const post = {
      ...runway,
      extraction: {
        ...runway.extraction!,
        event: {
          ...runway.extraction!.event!,
          occurrences: [{ starts: '2026-03-05', ends: '2027-06-10', precisionLevel: 'day', certaintyType: 'stated' }],
        },
      },
    } satisfies ContentSourceProcessedPostModel;
    const dates = card(post).get('[data-line="dates"]');
    expect(dates.text()).toContain('5 Mar 2026 – 10 Jun 2027');
  });

  it('lists the model, cost, latency, tokens and prompt in the mark tooltip', async () => {
    const mark = mount(ProviderMark, {
      props: { provider: 'google', model: 'gemini-2.5-flash', lines: ['tags gemini-2.5-flash · $0.0005 · p2'] },
    });
    wrappers.push(mark);
    expect(mark.get('[role="img"]').attributes('aria-label')).toBe('Gemini 2.5 Flash');
    await mark.get('[role="img"]').trigger('focus');
    await vi.waitFor(() => {
      expect(document.body.textContent).toContain('tags gemini-2.5-flash · $0.0005 · p2');
    });
  });
});

describe('processed post kind icons', () => {
  async function panel(post: ContentSourceProcessedPostModel) {
    session = {
      overviewOf: () => source,
      pageTitle: ref<string>(),
      readContentSourceProcessedPost: async () => ResultExtensions.ok({ post, evidence: [], passes: [] }),
      queryContentSourcePosts: async () =>
        ResultExtensions.ok({ items: [], matched: 0, total: 0, ignored: [], facets }),
    } as unknown as ScfdConsole;
    const wrapper = mount(ProcessedPostPanel, {
      props: { contentSourceId: source.contentSourceId, postId: post.postId },
      global: { stubs: { ConsoleLink: LinkStub } },
    });
    wrappers.push(wrapper);
    await flushPromises();
    return wrapper;
  }

  it('shows the extracted format’s glyph in its row', async () => {
    const extraction = runway.extraction!;
    const wrapper = await panel({
      ...runway,
      extraction: { ...extraction, event: { ...extraction.event!, formatType: 'market' } },
    });

    const field = wrapper.get('[data-field="formatType"]');
    expect(hasIcon(wrapper, field.get('svg').element, eventKindIcons.market)).toBe(true);
  });

  it('leaves an unrecognized event format without an event glyph', async () => {
    const extraction = runway.extraction!;
    const event = await panel({
      ...runway,
      extraction: { ...extraction, event: { ...extraction.event!, formatType: 'workshop' } },
    });
    expect(event.get('[data-field="formatType"]').find('svg').exists()).toBe(false);
  });
});

describe('processed and subject routes', () => {
  it('posts the processed query as its body, and reads every subject route with its query string', async () => {
    const fetch = vi.fn<typeof globalThis.fetch>(async (input) => {
      const path = new URL(String(input), 'https://console.example/').pathname;
      const data = path.endsWith('/processed/query')
        ? { items: [runway], matched: 1, total: 4, nextCursor: 'c2', ignored: [], facets: [] }
        : path.endsWith('/posts') || path.endsWith('/events')
          ? { data: [], next: 'n', hasMore: false }
          : path.endsWith('/calendar')
            ? []
            : path === '/api/subjects'
              ? { data: [{ id: 'e' }], next: '', hasMore: false }
              : { id: 'e', name: 'Tashkent Fashion Week', years: [] };
      return Response.json({ data });
    });
    const api = createScfdClient({ fetch });
    const query = { filters: { type: ['event'] }, sortType: 'collected', limit: 30, cursor: 'c1' } as const;
    const page = await api.queryContentSourceProcessed!('s', query);
    expect(page.ok && page.value.items[0]?.postId).toBe('runway');
    expect(page.ok && [page.value.matched, page.value.total, page.value.facets]).toEqual([1, 4, []]);
    const subjects = api.subjects!;
    expect((await subjects.search({ q: ' visa ', type: 'event', limit: 100 })).ok).toBe(true);
    expect((await subjects.get('e')).ok).toBe(true);
    expect((await subjects.posts('e', { year: 2025, limit: 200, cursor: 'x' })).ok).toBe(true);
    expect((await subjects.calendar({ from: '2026-11-19', to: '2027-11-19', type: 'event' })).ok).toBe(true);
    expect((await subjects.events({ limit: 10 })).ok).toBe(true);
    const calls = fetch.mock.calls.map(([url]) => {
      const address = new URL(String(url), 'https://console.example/');
      return `${address.pathname}${address.search}`;
    });
    expect(calls).toEqual([
      '/api/content-sources/s/processed/query',
      '/api/subjects?q=visa&type=event&limit=100',
      '/api/subjects/e',
      '/api/subjects/e/posts?year=2025&limit=200&cursor=x',
      '/api/subjects/calendar?from=2026-11-19&to=2027-11-19&type=event',
      '/api/subjects/events?limit=10',
    ]);
    const [, init] = fetch.mock.calls[0]!;
    expect(init?.method).toBe('POST');
    expect(JSON.parse(String(init?.body))).toEqual(query);
  });

  it('rejects a processed page without its tags, and a subject page without its cursor', async () => {
    const api = createScfdClient({
      fetch: async (input) =>
        Response.json({
          data: String(input).includes('/processed')
            ? { items: [{ postId: 'p', title: 't' }], matched: 1, total: 1, ignored: [], facets: [] }
            : { data: [{ postId: 'p' }], hasMore: false },
        }),
    });
    const page = await api.queryContentSourceProcessed!('s', {});
    expect(!page.ok && page.failure.code).toBe('protocol');
    const posts = await api.subjects!.posts('e');
    expect(!posts.ok && posts.failure.code).toBe('protocol');
  });
});
