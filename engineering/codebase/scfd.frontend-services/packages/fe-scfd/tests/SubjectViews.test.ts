import { defineComponent, h, ref, shallowRef, type PropType } from 'vue';
import { flushPromises, mount } from '@vue/test-utils';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { ApiFailureFactory } from '@wod-sdk-beta/fe/foundation/http';
import { ResultExtensions } from '@wod-sdk-beta/fe/foundation/results';
import type { ScfdConsole } from '../src/admin/scfdConsole/ScfdConsole';
import type { SubjectPostModel, SubjectSearchQuery, SubjectSummaryModel, SubjectTimelineModel } from '../src/contracts';
import { ChoicePicker } from '../src/to-extract/presentation/forms/choicePicker';
import SubjectsPanel from '../src/admin/scfdConsole/SubjectsPanel.vue';
import SubjectPanel from '../src/admin/scfdConsole/SubjectPanel.vue';
import { cadenceWords, occurrenceDates, roleWords } from '../src/admin/scfdConsole/SubjectWords';

let session: ScfdConsole;
vi.mock('../src/admin/scfdConsole/ScfdConsole', () => ({ useScfdConsole: () => session }));
const wrappers: ReturnType<typeof mount>[] = [];
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
  vi.useRealTimers();
});

const LinkStub = defineComponent({
  props: { to: { type: Object as PropType<Record<string, unknown>>, required: true } },
  setup(props, { slots }) {
    return () => h('a', { 'data-to': JSON.stringify(props.to) }, slots.default?.());
  },
});

const week: SubjectSummaryModel = {
  id: 'week',
  subjectType: 'event',
  name: 'Tashkent Fashion Week',
  aliases: ['Ташкентская неделя моды'],
  primaryDomain: 'style-fashion/womens-fashion',
  primaryDomainLabel: "Women's Fashion",
  status: 'active',
  cadenceType: 'annual',
  years: [
    { year: 2025, occurrences: 1, posts: 2 },
    { year: 2026, occurrences: 1, posts: 1 },
    { year: 2027, occurrences: 0, isPredicted: true, posts: 0 },
  ],
  predicted: '2027-11-21',
  occurrences: 2,
  posts: 3,
  contentSources: 2,
  lastSeenAtUtc: '2026-11-19T09:00:00Z',
};
const flatSummary: SubjectSummaryModel = {
  id: 'flat',
  subjectType: 'listing',
  name: '2-room flat, Chilonzor 9',
  aliases: [],
  primaryDomain: 'real-estate/apartments',
  primaryDomainLabel: 'Apartments',
  status: 'active',
  cadenceType: 'unknown',
  years: [{ year: 2024, occurrences: 0, posts: 1 }],
  occurrences: 0,
  posts: 1,
  contentSources: 1,
  lastSeenAtUtc: '2026-11-19T09:00:00Z',
};

describe('subject words', () => {
  it('writes dates at their precision, cadence and roles', () => {
    expect(occurrenceDates({ starts: '2026-10-01', precisionLevel: 'month' })).toBe('Oct 2026');
    expect(occurrenceDates({ starts: '2027-01-01', precisionLevel: 'year' })).toBe('2027');
    expect(
      occurrenceDates({ starts: '2026-11-21', ends: '2026-11-23', precisionLevel: 'day' }, new Date('2026-01-01')),
    ).toBe('21–23 Nov');
    expect(cadenceWords('annual')).toBe('Every year');
    expect(roleWords({ roleType: 'update', updates: ['dates', 'place'] })).toBe('update: dates, place');
  });
});

describe('subjects page', () => {
  function show() {
    const search = vi.fn(async ({ year }: SubjectSearchQuery) =>
      ResultExtensions.ok({
        data: [week, flatSummary].filter((found) => !year || found.years.some((row) => row.year === year)),
        next: '',
        hasMore: false,
      }),
    );
    const calendar = vi.fn(async () =>
      ResultExtensions.ok([
        {
          subjectId: 'week',
          subjectType: 'event',
          name: 'Tashkent Fashion Week',
          cadenceType: 'annual',
          posts: 1,
          occurrence: {
            id: 'o1',
            label: '2026',
            starts: '2026-11-21',
            ends: '2026-11-23',
            precisionLevel: 'day',
            certaintyType: 'stated',
            status: 'scheduled',
            place: { city: 'Tashkent' },
          },
        },
        {
          subjectId: 'week',
          subjectType: 'event',
          name: 'Tashkent Fashion Week',
          cadenceType: 'annual',
          posts: 0,
          occurrence: {
            id: 'o2',
            label: '2027',
            starts: '2027-11-21',
            precisionLevel: 'day',
            certaintyType: 'estimated',
            isPredicted: true,
            status: 'scheduled',
          },
        },
      ]),
    );
    session = {
      client: ref({}),
      searchSubjects: search,
      readSubjectCalendar: calendar,
    } as unknown as ScfdConsole;
    const wrapper = mount(SubjectsPanel, { global: { stubs: { ConsoleLink: LinkStub } } });
    wrappers.push(wrapper);
    return { wrapper, search, calendar };
  }

  it('lists the subjects with their years, next run and counts, and filters by type and year', async () => {
    vi.useFakeTimers();
    const { wrapper, search } = show();
    await flushPromises();
    expect(search).toHaveBeenCalledWith({ limit: 100 }, expect.any(AbortSignal));
    const rows = wrapper.findAll('[aria-label="Subjects"] > li');
    expect(rows).toHaveLength(2);
    expect(rows[0]!.text()).toContain('Tashkent Fashion Week');
    expect(rows[0]!.text()).toContain('Every year');
    expect(rows[0]!.text()).toContain("Women's Fashion");
    expect(rows[0]!.text()).toContain('2 runs · 3 posts · 2 sources');
    expect(rows[0]!.text()).toMatch(/next 21 Nov 2027/);
    expect(JSON.parse(rows[0]!.get('a[data-to]').attributes('data-to')!)).toEqual({ kind: 'subject', id: 'week' });

    const [type, year] = wrapper.findAllComponents(ChoicePicker);
    year!.vm.$emit('update:modelValue', '2024');
    await flushPromises();
    expect(search).toHaveBeenLastCalledWith({ year: 2024, limit: 100 }, expect.any(AbortSignal));
    expect(wrapper.findAll('[aria-label="Subjects"] > li').map((row) => row.find('a').text())).toEqual([
      '2-room flat, Chilonzor 9',
    ]);
    type!.vm.$emit('update:modelValue', 'event');
    await flushPromises();
    expect(search).toHaveBeenLastCalledWith({ year: 2024, type: 'event', limit: 100 }, expect.any(AbortSignal));

    await wrapper.get('input').setValue('  visa ');
    await vi.advanceTimersByTimeAsync(300);
    await flushPromises();
    expect(search).toHaveBeenLastCalledWith(
      { q: 'visa', year: 2024, type: 'event', limit: 100 },
      expect.any(AbortSignal),
    );
    vi.useRealTimers();
  });

  it('shows the calendar by month with the predicted run marked', async () => {
    const { wrapper, calendar } = show();
    await flushPromises();
    await wrapper
      .findAll('button')
      .find((button) => button.text() === 'Calendar')!
      .trigger('click');
    await flushPromises();
    expect(calendar).toHaveBeenCalledWith(
      { from: expect.stringMatching(/^\d{4}-\d{2}-\d{2}$/), to: expect.stringMatching(/^\d{4}-\d{2}-\d{2}$/) },
      expect.any(AbortSignal),
    );
    expect(wrapper.get('[aria-label="November 2026"]').text()).toContain('Tashkent');
    expect(wrapper.get('[aria-label="November 2026"]').text()).toContain('scheduled');
    expect(wrapper.get('[aria-label="November 2027"]').text()).toContain('predicted');
  });
});

describe('subject page', () => {
  const timeline: SubjectTimelineModel = {
    id: 'week',
    subjectType: 'event',
    name: 'Tashkent Fashion Week',
    aliases: ['Ташкентская неделя моды', 'Toshkent moda haftaligi'],
    primaryDomain: 'style-fashion/womens-fashion',
    primaryDomainLabel: "Women's Fashion",
    status: 'active',
    cadenceType: 'annual',
    cadenceConfidence: 0.86,
    firstSeenAtUtc: '2025-10-01T09:00:00Z',
    lastSeenAtUtc: '2026-11-19T09:00:00Z',
    posts: 3,
    contentSources: 2,
    years: [
      {
        year: 2025,
        posts: 1,
        occurrences: [
          {
            id: 'o25',
            label: '2025',
            starts: '2025-11-24',
            ends: '2025-11-26',
            precisionLevel: 'day',
            certaintyType: 'stated',
            status: 'held',
            place: { venue: 'Hilton', city: 'Tashkent', country: 'UZ' },
          },
        ],
      },
      {
        year: 2027,
        posts: 0,
        occurrences: [
          {
            id: 'o27',
            label: '2027',
            starts: '2027-11-21',
            precisionLevel: 'day',
            certaintyType: 'estimated',
            isPredicted: true,
            status: 'scheduled',
          },
        ],
      },
    ],
  };
  const posts: SubjectPostModel[] = [
    {
      postId: 'p1',
      roleType: 'update',
      updates: ['place'],
      year: 2026,
      title: 'Fashion week moves to the Youth Palace',
      contentSourceId: 'telegram',
      contentSource: 'Afisha Telegram',
      postedAt: '2026-11-07',
      firstSeenAtUtc: '2026-11-07T09:00:00Z',
      boundAtUtc: '2026-11-07T09:05:00Z',
    },
    {
      postId: 'p2',
      roleType: 'report',
      updates: [],
      year: 2025,
      title: 'Fashion week: the collections',
      contentSourceId: 'afisha',
      contentSource: 'Afisha.uz',
      postedAt: '2025-11-27',
      firstSeenAtUtc: '2025-11-27T09:00:00Z',
      boundAtUtc: '2025-11-27T09:05:00Z',
    },
  ];

  it('shows the names, cadence and next run, then each year with its runs and its posts by role', async () => {
    // A date of the current year is written without it, so the clock is pinned before the predicted year.
    vi.useFakeTimers({ toFake: ['Date'], now: new Date('2026-11-19T12:00:00Z') });
    const read = vi.fn(async () => ResultExtensions.ok(timeline));
    const page = vi.fn(async () => ResultExtensions.ok({ data: posts, next: 'n', hasMore: false }));
    session = {
      client: ref(null),
      pageTitle: shallowRef(),
      readSubject: read,
      readSubjectPosts: page,
    } as unknown as ScfdConsole;
    const wrapper = mount(SubjectPanel, { props: { subjectId: 'week' }, global: { stubs: { ConsoleLink: LinkStub } } });
    wrappers.push(wrapper);
    await flushPromises();

    expect(read).toHaveBeenCalledWith('week', expect.any(AbortSignal));
    expect(page).toHaveBeenCalledWith('week', { limit: 200 }, expect.any(AbortSignal));
    expect(wrapper.get('h1').text()).toBe('Tashkent Fashion Week');
    const facts = wrapper.get('aside[aria-label="Subject facts"]');
    expect(facts.text()).toContain('Ташкентская неделя моды · Toshkent moda haftaligi');
    expect(facts.text()).toContain('Every year');
    expect(facts.text()).toContain('86% sure');
    expect(facts.text()).toContain('21 Nov 2027 · predicted');
    expect(facts.text()).toContain('3 from 2 sources');
    expect(wrapper.findAll('section[aria-label]').map((section) => section.attributes('aria-label'))).toEqual([
      '2027',
      '2026',
      '2025',
    ]);
    const year2025 = wrapper.get('section[aria-label="2025"]');
    expect(year2025.get('[aria-label="Occurrences"]').text()).toContain('held');
    expect(year2025.get('[aria-label="Occurrences"]').text()).toContain('Hilton, Tashkent, UZ');
    expect(year2025.get('[aria-label="Posts"]').text()).toContain('report');
    const update = wrapper.get('section[aria-label="2026"] [aria-label="Posts"]');
    expect(update.text()).toContain('update: place');
    expect(update.text()).toContain('Afisha Telegram');
    expect(JSON.parse(update.get('a[data-to]').attributes('data-to')!)).toEqual({
      kind: 'source',
      id: 'telegram',
      tab: 'posts',
      post: 'p1',
    });
  });

  it('says a subject another workspace holds is not found', async () => {
    session = {
      client: ref(null),
      pageTitle: shallowRef(),
      readSubject: vi.fn(async () =>
        ResultExtensions.fail(ApiFailureFactory.create('http', new Response(null, { status: 404 }))),
      ),
      readSubjectPosts: vi.fn(async () => ResultExtensions.ok({ data: [], next: '', hasMore: false })),
    } as unknown as ScfdConsole;
    const wrapper = mount(SubjectPanel, { props: { subjectId: 'gone' }, global: { stubs: { ConsoleLink: LinkStub } } });
    wrappers.push(wrapper);
    await flushPromises();
    expect(wrapper.text()).toContain('Subject not found');
  });
});
