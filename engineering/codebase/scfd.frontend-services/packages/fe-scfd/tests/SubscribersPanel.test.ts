import { defineComponent, h, shallowRef, type PropType } from 'vue';
import { flushPromises, mount } from '@vue/test-utils';
import { afterEach, describe, expect, it, vi } from 'vitest';
import type { ScfdConsole } from '../src/admin/scfdConsole/ScfdConsole';
import type { PipelineModel, SubscriptionModel, TenantModel } from '../src/contracts';
import SubscribersPanel from '../src/admin/scfdConsole/SubscribersPanel.vue';
import { dateOf } from '../src/admin/scfdConsole/DateWords';
import { RussianSubscribers } from '../src/admin/scfdConsole/texts/subscribers/RussianSubscribers';
import { UzbekSubscribers } from '../src/admin/scfdConsole/texts/subscribers/UzbekSubscribers';

let session: ScfdConsole;
vi.mock('../src/admin/scfdConsole/ScfdConsole', () => ({ useScfdConsole: () => session }));
const wrappers: ReturnType<typeof mount>[] = [];
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
});

/** Renders a link with the place it names, so a test can read where it goes. */
const LinkStub = defineComponent({
  props: { to: { type: Object as PropType<Record<string, unknown>>, required: true } },
  setup(props, { slots }) {
    return () => h('a', { 'data-to': JSON.stringify(props.to) }, slots.default?.());
  },
});

const Since = '2026-11-10T09:01:00Z';
const tenant: TenantModel = {
  id: 't1',
  slug: 'events',
  name: 'Events',
  status: 'active',
  isPlatformCredentialsAllowed: false,
  createdAtUtc: Since,
} as TenantModel;
const pipeline = { id: 'p1', contentSourceId: 'afisha' } as PipelineModel;
const subscriptionOf = (id: string, fields: Partial<SubscriptionModel>): SubscriptionModel => ({
  id,
  tenantId: 't1',
  type: fields.pipelineId ? 'channel' : 'tag',
  rules: [],
  modeType: 'pull',
  backfillModeType: 'none',
  status: 'active',
  context: {},
  createdAtUtc: Since,
  ...fields,
});

function show(
  subscriptions: readonly SubscriptionModel[],
  {
    tenants = [tenant],
    tenantState = 'ready',
    subscriptionState = 'ready',
    pipelineState = 'ready',
    section = '',
  } = {},
) {
  const pipelines = pipelineState === 'ready' ? [pipeline] : [];
  session = {
    tenants: shallowRef(tenants),
    tenantState: shallowRef(tenantState),
    refresh: vi.fn(),
    subscriptions: shallowRef(subscriptions),
    subscriptionState: shallowRef(subscriptionState),
    pipelines: shallowRef(pipelines),
    pipelineState: shallowRef(pipelineState),
    pending: shallowRef(false),
    can: () => false,
    registerTenant: vi.fn(),
    subscribe: vi.fn(),
    sourceName: () => 'Afisha.uz',
    sectionLabel: () => 'Events',
    pipelineOf: (id: string) => pipelines.find((row) => row.id === id),
  } as unknown as ScfdConsole;
  const wrapper = mount(SubscribersPanel, {
    props: section ? { section } : {},
    global: { stubs: { ConsoleLink: LinkStub } },
  });
  wrappers.push(wrapper);
  return wrapper;
}
const rowsOf = (wrapper: ReturnType<typeof show>) => wrapper.findAll('[aria-label="Subscriptions"] > li');

describe('subscriptions', () => {
  it('names the source and section a section subscription follows, and since when', () => {
    const [row] = rowsOf(show([subscriptionOf('s1', { pipelineId: 'p1' })]));
    expect(row!.get('a[data-to]').text()).toBe('Afisha.uz · Events');
    expect(JSON.parse(row!.get('a[data-to]').attributes('data-to')!)).toEqual({ kind: 'source', id: 'afisha' });
    expect(row!.text()).toContain(`Events · pulls its posts · since ${dateOf(Since)}`);
  });

  it('reads tag and keyword subscriptions as what they follow, never as removed sources', () => {
    const rows = rowsOf(
      show([
        subscriptionOf('tag', { type: 'tag', rules: ['fashion', 'music'], schema: 'wod.event.v1' }),
        subscriptionOf('keyword', { type: 'keyword', rules: ['visa'] }),
        subscriptionOf('selection', { type: 'selector', schema: 'wod.event.v1' }),
        subscriptionOf('named', { type: 'selector', name: 'Autumn fairs' }),
      ]),
    );
    expect(rows.map((row) => row.get('[data-selection]').text())).toEqual([
      'Tag · fashion, music',
      'Keyword · visa',
      'A selection of posts',
      'Selector · Autumn fairs',
    ]);
    expect(rows[2]!.get('[data-selection]').attributes('title')).toBe('wod.event.v1');
    for (const row of rows) {
      expect(row.text()).not.toContain('no longer');
      expect(row.text()).toContain(`since ${dateOf(Since)}`);
    }
  });

  it('names the filter that narrows a section subscription', () => {
    const [row] = rowsOf(show([subscriptionOf('s1', { pipelineId: 'p1', filterKey: 'tag:music' })]));
    expect(row!.text()).toContain('pulls its posts · only tag music · since');
  });

  it('says when each subscriber last read and what waits for it', () => {
    const minutesAgo = (minutes: number) => new Date(Date.now() - minutes * 60_000).toISOString();
    const rows = rowsOf(
      show([
        subscriptionOf('keeps-up', { pipelineId: 'p1', lastReadAtUtc: minutesAgo(3), pending: 0 }),
        subscriptionOf('behind', {
          pipelineId: 'p1',
          lastReadAtUtc: minutesAgo(180),
          pending: 1,
          oldestPendingAtUtc: minutesAgo(120),
        }),
        subscriptionOf('never', {
          pipelineId: 'p1',
          pending: 1000,
          hasMorePending: true,
          oldestPendingAtUtc: minutesAgo(120),
        }),
        subscriptionOf('written', { pipelineId: 'p1' }),
        subscriptionOf('retired', { pipelineId: 'p1', status: 'archived', pending: 4 }),
      ]),
    );
    expect(rows.map((row) => row.find('[data-lag]').exists() && row.get('[data-lag]').text())).toEqual([
      'read 3 min ago · nothing waiting',
      'read 3 hours ago · 1 event waiting, the oldest came 2 hours ago',
      'never read · at least 1000 events waiting, the oldest came 2 hours ago',
      false,
      false,
    ]);
    expect(rows[0]!.get('[data-lag]').attributes('title')).toBeTruthy();
    expect(rows[2]!.get('[data-lag]').attributes('title')).toBeUndefined();
  });

  it('agrees with its count in Russian and Uzbek', () => {
    const russian = RussianSubscribers.subscriptions;
    const uzbek = UzbekSubscribers.subscriptions;
    const plain = (text: string) => text.replace(/\u00a0/g, ' ');
    expect(plain(russian.waiting(1, false, 'час назад'))).toBe('ждёт 1 событие, самое раннее пришло час назад');
    expect(plain(russian.waiting(3, false, 'час назад'))).toBe('ждут 3 события, самое раннее пришло час назад');
    expect(plain(russian.waiting(1000, true, 'вчера'))).toBe('ждут не меньше 1 000 событий, самое раннее пришло вчера');
    expect(plain(uzbek.waiting(1000, true, 'kecha'))).toBe('kamida 1 000 ta hodisa kutmoqda, eng eskisi kecha kelgan');
  });

  it('keeps the removed-source words for a section the workspace no longer holds', () => {
    const [row] = rowsOf(show([subscriptionOf('s1', { pipelineId: 'gone' })]));
    expect(row!.text()).toContain('A source no longer in this workspace');
    expect(row!.find('[data-selection]').exists()).toBe(false);
  });

  it('never calls a section removed when the sections could not be read', () => {
    const wrapper = show([subscriptionOf('s1', { pipelineId: 'p1' })], { pipelineState: 'unavailable' });
    expect(rowsOf(wrapper)[0]!.text()).toContain('Its section could not be loaded');
    expect(wrapper.text()).not.toContain('no longer in this workspace');
    expect(wrapper.text()).toContain('The sections could not be loaded.');
  });
});

describe('subscribers of one section', () => {
  it('says the reads failed, never that no one follows the section or that it is gone', () => {
    const wrapper = show([], { section: 'p1', subscriptionState: 'unavailable', pipelineState: 'unavailable' });
    expect(wrapper.text()).toContain('The section could not be loaded.');
    expect(wrapper.get('[data-subscribers-failed]').text()).toContain('The subscribers could not be loaded.');
    expect(wrapper.get('[data-subscriptions-failed]').text()).toContain('The subscriptions could not be loaded.');
    expect(wrapper.text()).not.toContain('No subscribers follow this section.');
    expect(wrapper.text()).not.toContain('No active subscriptions to this section.');
    expect(wrapper.text()).not.toContain('This section is unavailable in the open workspace.');
  });
});

describe('subscribers page while loading', () => {
  it('says the lists are loading until the first read lands, then that they are empty', async () => {
    const wrapper = show([], { tenants: [], tenantState: 'loading', subscriptionState: 'loading' });
    expect(wrapper.text()).toContain('Loading subscribers…');
    expect(wrapper.text()).toContain('Loading subscriptions…');
    expect(wrapper.text()).not.toContain('No subscribers yet.');
    expect(wrapper.text()).not.toContain('No subscriptions in this workspace.');

    for (const state of [session.tenantState, session.subscriptionState])
      (state as unknown as { value: string }).value = 'ready';
    await flushPromises();
    expect(wrapper.text()).not.toContain('Loading');
    expect(wrapper.text()).toContain('No subscribers yet.');
    expect(wrapper.text()).toContain('No subscriptions in this workspace.');
  });

  it('says the subscribers could not be loaded, with a Retry, instead of that there are none', async () => {
    const wrapper = show([], { tenants: [], tenantState: 'unavailable' });
    const failed = wrapper.get('[data-subscribers-failed]');
    expect(failed.text()).toContain('The subscribers could not be loaded.');
    expect(wrapper.text()).not.toContain('No subscribers yet.');
    await failed.get('button').trigger('click');
    expect(session.refresh).toHaveBeenCalledOnce();
  });

  it('shows what it already holds while the rest loads', () => {
    const wrapper = show([], { subscriptionState: 'loading' });
    expect(wrapper.get('[aria-label="Subscribers"]').text()).toContain('Events');
    expect(wrapper.text()).toContain('Loading subscriptions…');
  });
});
