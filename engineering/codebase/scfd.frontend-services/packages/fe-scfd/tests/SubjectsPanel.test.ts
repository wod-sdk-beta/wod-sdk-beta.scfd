import { defineComponent, h, ref, type PropType } from 'vue';
import { flushPromises, mount } from '@vue/test-utils';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { ApiFailureFactory } from '@wod-sdk-beta/fe/foundation/http';
import { ResultExtensions } from '@wod-sdk-beta/fe/foundation/results';
import type { LoadMore } from '@wod-sdk-beta/fe/foundation/virtualization';
import type { ScfdConsole } from '../src/admin/scfdConsole/ScfdConsole';
import type { SubjectCalendarEntryModel, SubjectSearchQuery, SubjectSummaryModel } from '../src/contracts';
import { ChoicePicker } from '../src/to-extract/presentation/forms/choicePicker';
import { ConsoleLanguage, showConsoleLanguage } from '../src/admin/scfdConsole/ConsoleLanguage';
import SubjectsPanel from '../src/admin/scfdConsole/SubjectsPanel.vue';
import { isoDay } from '../src/admin/scfdConsole/SubjectWords';
import { readServerClock } from '../src/kit/ServerClock';
import { MillisecondsPerDay } from '../src/to-extract/foundation/datetime/TimeUnits';

let session: ScfdConsole;
vi.mock('../src/admin/scfdConsole/ScfdConsole', () => ({ useScfdConsole: () => session }));
const wrappers: ReturnType<typeof mount>[] = [];
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
  window.history.replaceState(null, '', '/');
  return showConsoleLanguage(ConsoleLanguage.English);
});

/** Renders a link with the place it names and the classes it was given. */
const LinkStub = defineComponent({
  props: { to: { type: Object as PropType<Record<string, unknown>>, required: true } },
  setup(props, { slots }) {
    return () => h('a', { 'data-to': JSON.stringify(props.to) }, slots.default?.());
  },
});

const subjectOf = (id: string, year: number): SubjectSummaryModel => ({
  id,
  subjectType: 'event',
  name: `Subject ${id}`,
  aliases: [],
  status: 'active',
  cadenceType: 'annual',
  years: [{ year, occurrences: 1, posts: 1 }],
  occurrences: 1,
  posts: 1,
  contentSources: 1,
  lastSeenAtUtc: '2026-11-19T09:00:00Z',
});
const entry: SubjectCalendarEntryModel = {
  subjectId: 'week',
  subjectType: 'event',
  name: 'Tashkent Fashion Week',
  cadenceType: 'annual',
  posts: 1,
  occurrence: {
    id: 'o1',
    label: '2026',
    starts: '2026-11-21',
    precisionLevel: 'day',
    certaintyType: 'stated',
    status: 'scheduled',
  },
};

/** A panel over a pool read as the server reads it: a page after a cursor, or the best matches of a name alone. */
async function show(pool: readonly SubjectSummaryModel[], client: object | null = {}) {
  session = {
    client: ref(client),
    searchSubjects: vi.fn(async ({ q, year, limit = 20, cursor }: SubjectSearchQuery) => {
      const matches = pool.filter(
        (subject) => (!year || subject.years.some((row) => row.year === year)) && (!q || subject.name.includes(q)),
      );
      const start = cursor ? matches.findIndex((subject) => subject.id === cursor) + 1 : 0;
      const data = matches.slice(start, start + limit);
      return ResultExtensions.ok({
        data,
        next: q ? '' : (data.at(-1)?.id ?? ''),
        hasMore: !q && start + limit < matches.length,
      });
    }),
    readSubjectCalendar: vi.fn(async () => ResultExtensions.ok([entry])),
    reportReadFailure: vi.fn(),
  } as unknown as ScfdConsole;
  const wrapper = mount(SubjectsPanel, { global: { stubs: { ConsoleLink: LinkStub } } });
  wrappers.push(wrapper);
  await flushPromises();
  return wrapper;
}
type Panel = Awaited<ReturnType<typeof show>>;
const countOf = (wrapper: Panel) => wrapper.get('[data-subjects-count]').text();
const buttonOf = (wrapper: Panel, words: string) => wrapper.findAll('button').find((button) => button.text() === words);
const loaderOf = (wrapper: Panel) => (wrapper.vm as unknown as { loader: LoadMore<SubjectSummaryModel> }).loader;
const loadedIds = (wrapper: Panel) => loaderOf(wrapper).items.value.map((subject) => subject.id);

describe('subjects list rows', () => {
  const goneAtUtc = '2026-11-18T09:00:00Z';

  it.each([
    [ConsoleLanguage.English, 'removed'],
    [ConsoleLanguage.Russian, 'удалено'],
    [ConsoleLanguage.Uzbek, "o'chirilgan"],
  ])('says in %s which subject has every post gone, and nothing on a live one', async (language, word) => {
    await showConsoleLanguage(language);
    const wrapper = await show([{ ...subjectOf('gone', 2026), goneAtUtc }, subjectOf('live', 2026)]);
    const [gone, live] = wrapper.findAll('ul[aria-label] > li');
    const pill = gone!.get('[data-subject-gone]');
    expect(pill.text()).toContain(word);
    expect(pill.get('time').attributes('datetime')).toBe(goneAtUtc);
    expect(live!.find('[data-subject-gone]').exists()).toBe(false);
  });
});

describe('subjects list count', () => {
  const thisYear = new Date().getFullYear();
  const yearPicker = (wrapper: Awaited<ReturnType<typeof show>>) => wrapper.findAllComponents(ChoicePicker)[1]!;

  it('says how many subjects it found, asking the server for the year picked', async () => {
    const wrapper = await show([subjectOf('a', thisYear), subjectOf('b', thisYear - 1)]);
    expect(countOf(wrapper)).toBe('2 subjects');
    expect(countOf(wrapper)).not.toContain('Narrow the search');

    yearPicker(wrapper).vm.$emit('update:modelValue', String(thisYear - 1));
    await flushPromises();
    expect(session.searchSubjects).toHaveBeenLastCalledWith(
      { year: thisYear - 1, limit: 100 },
      expect.any(AbortSignal),
    );
    expect(countOf(wrapper)).toBe('1 subject');
  });

  it('finds the subjects of a year past the first 100', async () => {
    const newest = Array.from({ length: 100 }, (_, index) => subjectOf(`e${index}`, thisYear));
    const wrapper = await show([...newest, subjectOf('old', thisYear - 3)]);
    expect(countOf(wrapper)).toBe('100 subjects loaded, more below');

    yearPicker(wrapper).vm.$emit('update:modelValue', String(thisYear - 3));
    await flushPromises();
    expect(countOf(wrapper)).toBe('1 subject');
    expect(wrapper.get('[aria-label="Subjects"]').text()).toContain('Subject old');
  });

  it('offers the recent years and those of the listed subjects, and keeps them when one is picked', async () => {
    const wrapper = await show([subjectOf('a', thisYear - 20), subjectOf('b', thisYear + 2)]);
    const offered = () =>
      (yearPicker(wrapper).props() as { choices: { value: string }[] }).choices.map((choice) => choice.value);
    const recent = Array.from({ length: 10 }, (_, back) => String(thisYear + 1 - back));
    expect(offered()).toEqual(['', String(thisYear + 2), ...recent, String(thisYear - 20)]);

    yearPicker(wrapper).vm.$emit('update:modelValue', String(thisYear - 5));
    await flushPromises();
    expect(offered()).toEqual(['', ...recent]);
    expect(wrapper.text()).toContain('No subject matches.');
  });

  it.each([
    ['takes a year the search knows', '2019', { year: 2019, limit: 100 }],
    ['leaves out one past its last', '99999', { limit: 100 }],
    ['leaves out words', 'soon', { limit: 100 }],
  ] as const)('reads the year from the address and %s', async (_rule, asked, query) => {
    window.history.replaceState(null, '', `/?year=${asked}`);
    await show([subjectOf('a', thisYear)]);
    expect(session.searchSubjects).toHaveBeenCalledExactlyOnceWith(query, expect.any(AbortSignal));
  });

  it('shows no count when nothing was found', async () => {
    const wrapper = await show([]);
    expect(wrapper.find('[data-subjects-count]').exists()).toBe(false);
  });
});

describe('subjects past the first page', () => {
  const pool = Array.from({ length: 230 }, (_, index) => subjectOf(`e${index}`, 2026));

  it('loads each next page once Show more is pressed, to the end, without a gap or a repeat', async () => {
    const wrapper = await show(pool);
    expect(loadedIds(wrapper)).toHaveLength(100);

    await buttonOf(wrapper, 'Show more')!.trigger('click');
    await flushPromises();
    expect(session.searchSubjects).toHaveBeenLastCalledWith({ limit: 100, cursor: 'e99' }, expect.any(AbortSignal));
    expect(countOf(wrapper)).toBe('200 subjects loaded, more below');

    await loaderOf(wrapper).showMore();
    await flushPromises();
    expect(loadedIds(wrapper)).toEqual(pool.map((subject) => subject.id));
    expect(countOf(wrapper)).toBe('230 subjects');
    expect(buttonOf(wrapper, 'Show more')).toBeUndefined();
  });

  it('keeps what is loaded when the next page fails, and says so once', async () => {
    const wrapper = await show(pool);
    vi.mocked(session.searchSubjects).mockResolvedValueOnce(ResultExtensions.fail(ApiFailureFactory.create('timeout')));

    await buttonOf(wrapper, 'Show more')!.trigger('click');
    await flushPromises();
    expect(session.reportReadFailure).toHaveBeenCalledExactlyOnceWith(
      'Could not load more subjects.',
      expect.objectContaining({ code: 'timeout' }),
    );
    expect(loadedIds(wrapper)).toHaveLength(100);

    await buttonOf(wrapper, 'Show more')!.trigger('click');
    await flushPromises();
    expect(loadedIds(wrapper)).toHaveLength(200);
  });

  it('offers a retry when the first page fails', async () => {
    const wrapper = await show(pool);
    vi.mocked(session.searchSubjects).mockResolvedValueOnce(ResultExtensions.fail(ApiFailureFactory.create('timeout')));
    wrapper.findAllComponents(ChoicePicker)[1]!.vm.$emit('update:modelValue', '2026');
    await flushPromises();
    expect(wrapper.text()).toContain('Could not load subjects');
    expect(wrapper.find('[data-subjects-count]').exists()).toBe(false);

    await buttonOf(wrapper, 'Retry')!.trigger('click');
    await flushPromises();
    expect(countOf(wrapper)).toBe('100 subjects loaded, more below');
  });

  it('shows the best 100 of a name alone, and says there may be more', async () => {
    window.history.replaceState(null, '', '/?q=Subject');
    const wrapper = await show(pool);
    expect(session.searchSubjects).toHaveBeenCalledExactlyOnceWith(
      { q: 'Subject', limit: 100 },
      expect.any(AbortSignal),
    );
    expect(countOf(wrapper)).toBe('100 subjects · First 100 only. Narrow the search to see the rest.');
    expect(buttonOf(wrapper, 'Show more')).toBeUndefined();
  });

  it('keeps its pages under the calendar, which reads no list, and looks for newer subjects on its return', async () => {
    const wrapper = await show(pool);
    await buttonOf(wrapper, 'Show more')!.trigger('click');
    await flushPromises();
    vi.mocked(session.searchSubjects).mockClear();

    await buttonOf(wrapper, 'Calendar')!.trigger('click');
    await flushPromises();
    expect(session.readSubjectCalendar).toHaveBeenCalledTimes(1);
    expect(session.searchSubjects).not.toHaveBeenCalled();

    await buttonOf(wrapper, 'List')!.trigger('click');
    await flushPromises();
    expect(session.searchSubjects).toHaveBeenCalledExactlyOnceWith({ limit: 100 }, expect.any(AbortSignal));
    expect(loadedIds(wrapper)).toHaveLength(200);
  });

  it('starts over with another client', async () => {
    const wrapper = await show(pool);
    await buttonOf(wrapper, 'Show more')!.trigger('click');
    await flushPromises();

    (session.client as { value: unknown }).value = {};
    await flushPromises();
    expect(session.searchSubjects).toHaveBeenLastCalledWith({ limit: 100 }, expect.any(AbortSignal));
    expect(loadedIds(wrapper)).toHaveLength(100);
  });

  it('waits for a client, and then reads once', async () => {
    const wrapper = await show(pool, null);
    expect(session.searchSubjects).not.toHaveBeenCalled();
    expect(session.reportReadFailure).not.toHaveBeenCalled();

    (session.client as { value: unknown }).value = {};
    await flushPromises();
    expect(session.searchSubjects).toHaveBeenCalledTimes(1);
    expect(loadedIds(wrapper)).toHaveLength(100);
  });
});

describe('subjects calendar', () => {
  it('starts on the server’s day when the device’s clock is days ahead', async () => {
    const hear = (time: number) => readServerClock(new Headers({ Date: new Date(time).toUTCString() }), Date.now());
    const serverDay = Date.now() - 3 * MillisecondsPerDay;
    hear(serverDay);
    window.history.replaceState(null, '', '/?view=calendar');
    await show([]);
    hear(Date.now());
    expect(session.readSubjectCalendar).toHaveBeenCalledWith(
      expect.objectContaining({ from: isoDay(new Date(serverDay)) }),
      expect.any(AbortSignal),
    );
  });

  it('heads each month one level below the page title, its entries linking on', async () => {
    const wrapper = await show([]);
    await wrapper
      .findAll('button')
      .find((button) => button.text() === 'Calendar')!
      .trigger('click');
    await flushPromises();
    const month = wrapper.get('section[aria-label="November 2026"]');
    expect(month.get('h2').text()).toBe('November 2026');
    expect(wrapper.find('h3').exists()).toBe(false);
    expect(month.find('a[data-to]').exists()).toBe(true);
  });
});
