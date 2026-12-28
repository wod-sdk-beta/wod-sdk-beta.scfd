import { defineComponent, h, ref, type PropType } from 'vue';
import { flushPromises, mount } from '@vue/test-utils';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { ResultExtensions } from '@wod-sdk-beta/fe/foundation/results';
import type { ScfdConsole } from '../src/admin/scfdConsole/ScfdConsole';
import type { SubjectCalendarEntryModel, SubjectSearchQuery, SubjectSummaryModel } from '../src/contracts';
import { ChoicePicker } from '../src/to-extract/presentation/forms/choicePicker';
import SubjectsPanel from '../src/admin/scfdConsole/SubjectsPanel.vue';

let session: ScfdConsole;
vi.mock('../src/admin/scfdConsole/ScfdConsole', () => ({ useScfdConsole: () => session }));
const wrappers: ReturnType<typeof mount>[] = [];
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
  window.history.replaceState(null, '', '/');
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

/** A panel over a search that filters by year before it cuts, as the server does. */
async function show(pool: readonly SubjectSummaryModel[]) {
  session = {
    client: ref(null),
    searchSubjects: vi.fn(async ({ year, limit }: SubjectSearchQuery) =>
      ResultExtensions.ok(
        pool.filter((subject) => !year || subject.years.some((row) => row.year === year)).slice(0, limit),
      ),
    ),
    readSubjectCalendar: vi.fn(async () => ResultExtensions.ok([entry])),
  } as unknown as ScfdConsole;
  const wrapper = mount(SubjectsPanel, { global: { stubs: { ConsoleLink: LinkStub } } });
  wrappers.push(wrapper);
  await flushPromises();
  return wrapper;
}
const countOf = (wrapper: Awaited<ReturnType<typeof show>>) => wrapper.get('[data-subjects-count]').text();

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
    expect(countOf(wrapper)).toContain('100 subjects');
    expect(countOf(wrapper)).toContain('First 100 only. Narrow the search to see the rest.');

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

describe('subjects row links', () => {
  const ring = [
    'focus-visible:after:outline-2',
    'focus-visible:after:-outline-offset-2',
    'focus-visible:after:outline-ring',
  ];

  it('keep a visible focus ring over the whole row in the list', async () => {
    const wrapper = await show([subjectOf('a', 2026)]);
    const link = wrapper.get('[aria-label="Subjects"] a[data-to]');
    expect(link.classes()).toEqual(expect.arrayContaining(ring));
    expect(link.classes()).toContain('after:inset-0');
  });

  it('keep it on the calendar too, under month headings one level below the page title', async () => {
    const wrapper = await show([]);
    await wrapper
      .findAll('button')
      .find((button) => button.text() === 'Calendar')!
      .trigger('click');
    await flushPromises();
    const month = wrapper.get('section[aria-label="November 2026"]');
    expect(month.get('h2').text()).toBe('November 2026');
    expect(wrapper.find('h3').exists()).toBe(false);
    expect(month.get('a[data-to]').classes()).toEqual(expect.arrayContaining(ring));
  });
});
