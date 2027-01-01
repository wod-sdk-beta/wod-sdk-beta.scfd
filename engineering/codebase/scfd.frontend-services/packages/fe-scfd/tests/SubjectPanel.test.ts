import { defineComponent, h, ref, shallowRef, type PropType } from 'vue';
import { flushPromises, mount } from '@vue/test-utils';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { ApiFailureFactory } from '@wod-sdk-beta/fe/foundation/http';
import { ResultExtensions } from '@wod-sdk-beta/fe/foundation/results';
import type { ScfdConsole } from '../src/admin/scfdConsole/ScfdConsole';
import type { SubjectPostModel, SubjectTimelineModel } from '../src/contracts';
import BackLink from '../src/admin/scfdConsole/BackLink.vue';
import SubjectPanel from '../src/admin/scfdConsole/SubjectPanel.vue';

let session: ScfdConsole;
vi.mock('../src/admin/scfdConsole/ScfdConsole', () => ({ useScfdConsole: () => session }));
const wrappers: ReturnType<typeof mount>[] = [];
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
  vi.useRealTimers();
});

/** Renders a link with the place it names, so a test can read where it goes. */
const LinkStub = defineComponent({
  props: { to: { type: Object as PropType<Record<string, unknown>>, required: true } },
  setup(props, { slots }) {
    return () => h('a', { 'data-to': JSON.stringify(props.to) }, slots.default?.());
  },
});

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
const post = (postId: string, year: number, title: string): SubjectPostModel => ({
  postId,
  roleType: 'report',
  updates: [],
  year,
  title,
  contentSourceId: 'afisha',
  contentSource: 'Afisha.uz',
  postedAt: `${year}-11-27`,
  firstSeenAtUtc: `${year}-11-27T09:00:00Z`,
  boundAtUtc: `${year}-11-27T09:05:00Z`,
});
const failure = () => ResultExtensions.fail(ApiFailureFactory.create('http', new Response(null, { status: 500 })));

type Read = ScfdConsole['readSubject'];
type Page = ScfdConsole['readSubjectPosts'];

async function show(read: Read, page: Page) {
  session = {
    client: ref(null),
    pageTitle: shallowRef<string>(),
    readSubject: read,
    readSubjectPosts: page,
  } as unknown as ScfdConsole;
  const wrapper = mount(SubjectPanel, { props: { subjectId: 'week' }, global: { stubs: { ConsoleLink: LinkStub } } });
  wrappers.push(wrapper);
  await flushPromises();
  return wrapper;
}
const readOk = (value: SubjectTimelineModel = timeline) =>
  vi.fn(async () => ResultExtensions.ok(value)) as unknown as Read;
const pageOk = (data: SubjectPostModel[] = [], hasMore = false) =>
  vi.fn(async () => ResultExtensions.ok({ data, next: 'n', hasMore })) as unknown as Page;
const buttonNamed = (wrapper: Awaited<ReturnType<typeof show>>, name: string) =>
  wrapper.findAll('button').find((button) => button.text() === name);

describe('subject page header', () => {
  it("titles the page with the subject's own name and links back through the shared back link", async () => {
    const wrapper = await show(readOk(), pageOk());
    expect(wrapper.get('h1').text()).toBe('Tashkent Fashion Week');
    expect(session.pageTitle.value).toBe('Tashkent Fashion Week');
    expect(wrapper.findComponent(BackLink).props()).toEqual({ to: { kind: 'subjects' }, label: 'All subjects' });
    const back = wrapper.findComponent(BackLink).get('a[data-to]');
    expect(back.text()).toBe('All subjects');
    expect(JSON.parse(back.attributes('data-to')!)).toEqual({ kind: 'subjects' });

    wrapper.unmount();
    wrappers.splice(0);
    expect(session.pageTitle.value).toBeUndefined();
  });

  it('says when every post of the subject is gone, and says nothing while one is live', async () => {
    const live = await show(readOk(), pageOk());
    expect(live.find('[data-subject-gone]').exists()).toBe(false);

    const goneAtUtc = '2026-11-18T09:00:00Z';
    const gone = await show(readOk({ ...timeline, goneAtUtc }), pageOk());
    const pill = gone.get('header [data-subject-gone]');
    expect(pill.text()).toContain('removed');
    expect(pill.get('time').attributes('datetime')).toBe(goneAtUtc);
  });

  it('keeps the generic word when the subject carries no name', async () => {
    const wrapper = await show(readOk({ ...timeline, name: '  ' }), pageOk());
    expect(wrapper.get('h1').text()).toBe('Subject');
    expect(session.pageTitle.value).toBeUndefined();
  });
});

describe('subject page layout', () => {
  it('puts the facts ahead of the years, in a column of their own', async () => {
    // A date of the current year is written without it, so the clock is pinned before the predicted year.
    vi.useFakeTimers({ toFake: ['Date'], now: new Date('2026-11-19T12:00:00Z') });
    // `ConsoleLooks.browser.ts` measures the side column and the stacked order.
    const wrapper = await show(readOk(), pageOk([post('p1', 2025, 'Fashion week: the collections')]));
    const aside = wrapper.get('aside[aria-label="Subject facts"]');
    expect(aside.find('section[aria-label]').exists()).toBe(false);
    const years = wrapper.findAll('section[aria-label]');
    expect(years.map((section) => section.attributes('aria-label'))).toEqual(['2027', '2025']);
    expect(aside.element.compareDocumentPosition(years[0]!.element) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();

    const facts = aside.text();
    expect(facts).toContain('Every year');
    expect(facts).toContain('86% sure');
    expect(facts).toContain('21 Nov 2027 · predicted');
    expect(facts).toContain('3 from 2 sources');
    expect(facts).toContain('Seen');
    expect(facts).toContain('Also known as');
    expect(facts).toContain('Ташкентская неделя моды · Toshkent moda haftaligi');
  });

  it('keeps heading levels in order', async () => {
    const wrapper = await show(readOk(), pageOk([post('p1', 2025, 'Fashion week: the collections')]));
    expect(wrapper.findAll('h1')).toHaveLength(1);
    expect(wrapper.find('h3').exists()).toBe(false);
    expect(wrapper.findAll('h2').map((heading) => heading.text())).toEqual([
      'Facts',
      expect.stringMatching(/^2027/),
      expect.stringMatching(/^2025/),
    ]);
  });
});

describe('subject page years', () => {
  it('lists a post in every year its occurrence has a day in, and one without an occurrence in its own', async () => {
    const run = { ...timeline.years[0]!.occurrences[0]!, starts: '2025-12-28', ends: '2026-01-05' };
    const years = [2025, 2026].map((year) => ({ year, posts: 1, occurrences: [run] }));
    const wrapper = await show(
      readOk({ ...timeline, years }),
      pageOk([
        { ...post('p1', 2025, 'Winter run'), occurrenceId: run.id },
        post('p2', 2025, 'Season review'),
        post('p3', 2024, 'First plans'),
      ]),
    );
    const titlesOf = (year: number) =>
      wrapper.findAll(`section[aria-label="${year}"] [aria-label="Posts"] a`).map((link) => link.text());

    expect(titlesOf(2026)).toEqual(['Winter run']);
    expect(titlesOf(2025)).toEqual(['Winter run', 'Season review']);
    expect(titlesOf(2024)).toEqual(['First plans']);
  });
});

describe('subject page partial posts', () => {
  it('says the posts failed and reads them again on Retry', async () => {
    const page = vi
      .fn()
      .mockResolvedValueOnce(failure())
      .mockResolvedValueOnce(
        ResultExtensions.ok({ data: [post('p1', 2025, 'Collections')], next: '', hasMore: false }),
      );
    const wrapper = await show(readOk(), page as unknown as Page);
    expect(wrapper.get('[data-posts-failed]').text()).toContain('This subject’s posts could not be loaded.');

    await buttonNamed(wrapper, 'Retry')!.trigger('click');
    await flushPromises();
    expect(page).toHaveBeenLastCalledWith('week', { limit: 200 }, expect.any(AbortSignal));
    expect(wrapper.find('[data-posts-failed]').exists()).toBe(false);
    expect(wrapper.get('section[aria-label="2025"] [aria-label="Posts"]').text()).toContain('Collections');
  });

  it('says when more posts failed to load and retries from the same page', async () => {
    const page = vi
      .fn()
      .mockResolvedValueOnce(ResultExtensions.ok({ data: [post('p1', 2025, 'First')], next: 'n2', hasMore: true }))
      .mockResolvedValueOnce(failure())
      .mockResolvedValueOnce(ResultExtensions.ok({ data: [post('p2', 2025, 'Second')], next: '', hasMore: false }));
    const wrapper = await show(readOk(), page as unknown as Page);

    await buttonNamed(wrapper, 'Show more posts')!.trigger('click');
    await flushPromises();
    expect(wrapper.get('[data-more-failed] [role="alert"]').text()).toBe('More posts could not be loaded.');
    expect(buttonNamed(wrapper, 'Show more posts')).toBeUndefined();

    await buttonNamed(wrapper, 'Retry')!.trigger('click');
    await flushPromises();
    expect(page).toHaveBeenLastCalledWith('week', { limit: 200, cursor: 'n2' }, expect.any(AbortSignal));
    expect(wrapper.find('[data-more-failed]').exists()).toBe(false);
    expect(wrapper.get('section[aria-label="2025"] [aria-label="Posts"]').text()).toContain('Second');
    expect(buttonNamed(wrapper, 'Retry')).toBeUndefined();
  });
});

describe('subject page states', () => {
  it('offers a retry when the subject could not be read', async () => {
    const read = vi.fn().mockResolvedValueOnce(failure()).mockResolvedValueOnce(ResultExtensions.ok(timeline));
    const wrapper = await show(read as unknown as Read, pageOk());
    expect(wrapper.text()).toContain('This subject could not be loaded.');

    await buttonNamed(wrapper, 'Retry')!.trigger('click');
    await flushPromises();
    expect(wrapper.get('h1').text()).toBe('Tashkent Fashion Week');
  });

  it('says a subject another workspace holds is not found and sets no page title', async () => {
    const read = vi.fn(async () =>
      ResultExtensions.fail(ApiFailureFactory.create('http', new Response(null, { status: 404 }))),
    );
    const wrapper = await show(read as unknown as Read, pageOk());
    expect(wrapper.text()).toContain('Subject not found');
    expect(session.pageTitle.value).toBeUndefined();
  });
});
