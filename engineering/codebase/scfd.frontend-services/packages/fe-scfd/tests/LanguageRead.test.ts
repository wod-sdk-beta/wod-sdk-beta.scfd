import { flushPromises, mount, type VueWrapper } from '@vue/test-utils';
import { cursorPaging, useLoadMore, type LoadMore } from '@wod-sdk-beta/fe/foundation/virtualization';
import { ApiFailureFactory } from '@wod-sdk-beta/fe/foundation/http';
import { ResultExtensions } from '@wod-sdk-beta/fe/foundation/results';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { defineComponent, h, ref, shallowRef } from 'vue';
import { inShownLanguage } from '../src/admin/scfdConsole/ConsoleClientRead';
import { consoleLanguage, ConsoleLanguage, showConsoleLanguage } from '../src/admin/scfdConsole/ConsoleLanguage';
import { ScfdConsoleKey } from '../src/admin/scfdConsole/ScfdConsole';
import SubjectPanel from '../src/admin/scfdConsole/SubjectPanel.vue';
import SubjectsPanel from '../src/admin/scfdConsole/SubjectsPanel.vue';
import { useLanguageListRead } from '../src/admin/scfdConsole/UseLanguageRead';
import type { ScfdClient } from '../src/kit';

const wrappers: VueWrapper[] = [];
afterEach(async () => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
  window.history.replaceState(null, '', '/');
  await showConsoleLanguage(ConsoleLanguage.English);
});

interface Row {
  readonly id: string;
  readonly label: string;
}

/** The size of the head page, and the most a page holds. */
const Pages = { minimum: 3, maximum: 5 };

/** A list of `count` rows whose labels name the language they were asked in. */
function mountList(count: number) {
  const reads: { cursor: string | null; language: string }[] = [];
  const served = { count };
  let hold: Promise<void> | undefined;
  const source = cursorPaging<Row>(({ cursor, limit }) =>
    inShownLanguage(async () => {
      const language = consoleLanguage();
      reads.push({ cursor, language });
      await hold;
      const start = Number(cursor ?? 0);
      const end = Math.min(start + limit, served.count);
      const items = Array.from({ length: end - start }, (_, at) => ({ id: `${start + at}`, label: language }));
      return ResultExtensions.ok({ items, next: end < served.count ? String(end) : null });
    }),
  );
  let loader!: LoadMore<Row, string>;
  const List = defineComponent({
    setup() {
      const list = ref<HTMLElement>();
      const key = (row: Row) => row.id;
      loader = useLoadMore<Row, string>({ source, key, list, pageSizes: Pages, isWindowed: false });
      useLanguageListRead(loader, source, key, () => Pages);
      return () => h('ul', { ref: list });
    },
  });
  wrappers.push(mount(List, { attachTo: document.body }));
  const labels = () => loader.items.value.map((row) => row.label);
  const holdReads = () => {
    let release!: () => void;
    hold = new Promise((resolve) => (release = resolve));
    return () => {
      hold = undefined;
      release();
    };
  };
  return { loader: () => loader, reads, served, labels, holdReads };
}

describe('a long list after a language switch', () => {
  it('reads every loaded page again in place, and no further', async () => {
    const { loader, reads, labels } = mountList(40);
    await flushPromises();
    await loader().showMore();
    await loader().showMore();
    await flushPromises();
    const loaded = loader().items.value.map((row) => row.id);
    expect(loaded.length).toBeGreaterThan(Pages.maximum);

    reads.length = 0;
    await showConsoleLanguage(ConsoleLanguage.Russian);
    await flushPromises();

    expect(loader().items.value.map((row) => row.id)).toEqual(loaded);
    expect(new Set(labels())).toEqual(new Set(['ru']));
    expect(reads.length).toBeLessThanOrEqual(1 + Math.ceil(loaded.length / Pages.maximum) + 1);
  });

  it('keeps nothing of the old language when the switch falls into a read', async () => {
    const { loader, labels, holdReads } = mountList(40);
    await flushPromises();
    const release = holdReads();
    const more = loader().showMore();
    await showConsoleLanguage(ConsoleLanguage.Uzbek);
    release();
    await more;
    await flushPromises();
    expect(loader().items.value.length).toBeGreaterThan(Pages.minimum);
    expect(new Set(labels())).toEqual(new Set(['uz']));
  });

  it('stops after the loaded length when loaded items have left the list', async () => {
    const { loader, reads, served } = mountList(9);
    await flushPromises();
    await loader().showMore();
    await loader().showMore();
    await flushPromises();
    served.count = 4;
    reads.length = 0;
    await showConsoleLanguage(ConsoleLanguage.Russian);
    await flushPromises();
    expect(reads.length).toBeLessThanOrEqual(4);
  });
});

/** The label of one domain by the language a request is made in. */
const DomainLabels = { en: 'Women’s Fashion', ru: 'Женская мода', uz: 'Ayollar modasi' };

const subject = () => ({
  id: 'subject-1',
  subjectType: 'event',
  name: 'Visa Fashion Week',
  aliases: [],
  primaryDomain: 'style-fashion/womens-fashion',
  primaryDomainLabel: DomainLabels[consoleLanguage()],
  status: 'active',
  cadenceType: 'annual',
  cadenceConfidence: 1,
  firstSeenAtUtc: '2026-11-19T09:00:00Z',
  lastSeenAtUtc: '2026-11-19T09:00:00Z',
  posts: 1,
  contentSources: 1,
  occurrences: 1,
  years: [],
});

/** A console session whose answers are worded by the language they are asked in, or fail. */
function sessionOf(answers: Record<string, () => unknown>) {
  let isFailing = false;
  const session: Record<string, unknown> = {
    client: shallowRef({} as ScfdClient),
    navigation: shallowRef(undefined),
    pageTitle: ref<string>(),
    reportReadFailure: vi.fn(),
  };
  for (const [name, answer] of Object.entries(answers))
    session[name] = vi.fn(async () =>
      isFailing ? ResultExtensions.fail(ApiFailureFactory.create('timeout')) : ResultExtensions.ok(answer()),
    );
  return { session, fail: () => (isFailing = true) };
}

function mountPanel(panel: Parameters<typeof mount>[0], props: object, session: object) {
  const wrapper = mount(panel, {
    props,
    attachTo: document.body,
    global: { provide: { [ScfdConsoleKey as symbol]: session } },
  }) as unknown as VueWrapper;
  wrappers.push(wrapper);
  return wrapper;
}

describe('a page that reads for itself', () => {
  it('shows a subject’s domain in the next language, with its posts and its scroll as they were', async () => {
    const posts = { data: [], next: '', hasMore: false };
    const { session } = sessionOf({ readSubject: subject, readSubjectPosts: () => posts });
    const wrapper = mountPanel(SubjectPanel, { subjectId: 'subject-1' }, session);
    await flushPromises();
    expect(wrapper.text()).toContain(DomainLabels.en);
    const heading = wrapper.get('h1').element;

    await showConsoleLanguage(ConsoleLanguage.Russian);
    await flushPromises();

    expect(wrapper.text()).toContain(DomainLabels.ru);
    expect(wrapper.text()).not.toContain(DomainLabels.en);
    expect(wrapper.get('h1').element).toBe(heading);
    expect(session.readSubjectPosts).toHaveBeenCalledTimes(1);
  });

  it('keeps the list and the typed search while the subjects are read again', async () => {
    const { session, fail } = sessionOf({
      searchSubjects: () => ({ data: [subject()], next: '', hasMore: false }),
    });
    const wrapper = mountPanel(SubjectsPanel, {}, session);
    await flushPromises();
    const input = wrapper.get<HTMLInputElement>('input[type="search"], input[type="text"]');
    await input.setValue('vis');

    const switched = showConsoleLanguage(ConsoleLanguage.Uzbek);
    await switched;
    expect(wrapper.text()).toContain('Visa Fashion Week');
    await flushPromises();
    expect(wrapper.text()).toContain(DomainLabels.uz);
    expect(input.element.value).toBe('vis');

    fail();
    await showConsoleLanguage(ConsoleLanguage.Russian);
    await flushPromises();
    expect(wrapper.text()).toContain('Visa Fashion Week');
    expect(session.reportReadFailure).toHaveBeenCalledTimes(1);
  });
});
