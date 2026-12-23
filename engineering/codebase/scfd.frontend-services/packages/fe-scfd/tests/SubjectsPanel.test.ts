import { defineComponent, h, ref, type PropType } from 'vue';
import { flushPromises, mount } from '@vue/test-utils';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { ResultExtensions } from '@wod-sdk-beta/fe/foundation/results';
import type { ScfdConsole } from '../src/admin/scfdConsole/ScfdConsole';
import type { SubjectCalendarEntryModel, SubjectSummaryModel } from '../src/contracts';
import ChoicePicker from '../src/admin/scfdConsole/ChoicePicker.vue';
import SubjectsPanel from '../src/admin/scfdConsole/SubjectsPanel.vue';

let session: ScfdConsole;
vi.mock('../src/admin/scfdConsole/ScfdConsole', () => ({ useScfdConsole: () => session }));
const wrappers: ReturnType<typeof mount>[] = [];
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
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

async function show(found: readonly SubjectSummaryModel[]) {
  session = {
    client: ref(null),
    searchSubjects: vi.fn(async () => ResultExtensions.ok(found)),
    readSubjectCalendar: vi.fn(async () => ResultExtensions.ok([entry])),
  } as unknown as ScfdConsole;
  const wrapper = mount(SubjectsPanel, { global: { stubs: { ConsoleLink: LinkStub } } });
  wrappers.push(wrapper);
  await flushPromises();
  return wrapper;
}
const countOf = (wrapper: Awaited<ReturnType<typeof show>>) => wrapper.get('[data-subjects-count]').text();

describe('subjects list count', () => {
  it('says how many subjects it found, and how many the year filter leaves', async () => {
    const wrapper = await show([subjectOf('a', 2026), subjectOf('b', 2025)]);
    expect(countOf(wrapper)).toBe('2 subjects');
    expect(countOf(wrapper)).not.toContain('Narrow the search');

    const [, year] = wrapper.findAllComponents(ChoicePicker);
    year!.vm.$emit('update:modelValue', '2025');
    await flushPromises();
    expect(countOf(wrapper)).toBe('1 of 2 subjects');
  });

  it('says the list is only the first 100 when the search returns its limit', async () => {
    const wrapper = await show(Array.from({ length: 100 }, (_, index) => subjectOf(`e${index}`, 2026)));
    expect(countOf(wrapper)).toContain('100 subjects');
    expect(countOf(wrapper)).toContain('First 100 only. Narrow the search to see the rest.');

    const [, year] = wrapper.findAllComponents(ChoicePicker);
    year!.vm.$emit('update:modelValue', '2024');
    await flushPromises();
    expect(countOf(wrapper)).toContain('0 of 100 subjects');
    expect(countOf(wrapper)).toContain('Narrow the search');
    // The year filter reads only these 100, so an empty list is never put as "none".
    expect(wrapper.text()).not.toContain('No subject matches.');
    expect(wrapper.text()).toContain('None of the first 100 subjects has a run in 2024.');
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
