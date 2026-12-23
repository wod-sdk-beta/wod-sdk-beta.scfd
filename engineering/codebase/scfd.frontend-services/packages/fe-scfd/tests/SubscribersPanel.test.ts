import { defineComponent, h, shallowRef, type PropType } from 'vue';
import { flushPromises, mount } from '@vue/test-utils';
import { afterEach, describe, expect, it, vi } from 'vitest';
import type { ScfdConsole } from '../src/admin/scfdConsole/ScfdConsole';
import type { PipelineModel, SubscriptionModel, TenantModel } from '../src/contracts';
import SubscribersPanel from '../src/admin/scfdConsole/SubscribersPanel.vue';
import { dateOf } from '../src/admin/scfdConsole/ContentSourceWords';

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
  modeType: 'pull',
  status: 'active',
  context: {},
  createdAtUtc: Since,
  ...fields,
});

function show(
  subscriptions: readonly SubscriptionModel[],
  { loaded = true, tenants = [tenant], tenantState = 'ready' } = {},
) {
  const pipelines = [pipeline];
  session = {
    loaded: shallowRef(loaded),
    tenants: shallowRef(tenants),
    tenantState: shallowRef(tenantState),
    refresh: vi.fn(),
    subscriptions: shallowRef(subscriptions),
    subscriptionState: shallowRef('ready'),
    retrySubscriptions: vi.fn(),
    pipelines: shallowRef(pipelines),
    pending: shallowRef(false),
    can: () => false,
    registerTenant: vi.fn(),
    subscribe: vi.fn(),
    sourceName: () => 'Afisha.uz',
    sectionLabel: () => 'Events',
    pipelineOf: (id: string) => pipelines.find((row) => row.id === id),
  } as unknown as ScfdConsole;
  const wrapper = mount(SubscribersPanel, { global: { stubs: { ConsoleLink: LinkStub } } });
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
        subscriptionOf('tag', { filterKey: 'tag:fashion', schema: 'wod.event.v1' }),
        subscriptionOf('keyword', { filterKey: 'keyword:visa' }),
        subscriptionOf('selection', { schema: 'wod.event.v1' }),
      ]),
    );
    expect(rows.map((row) => row.get('[data-selection]').text())).toEqual([
      'Tag · fashion',
      'Keyword · visa',
      'A selection of posts',
    ]);
    expect(rows[2]!.get('[data-selection]').attributes('title')).toBe('wod.event.v1');
    for (const row of rows) {
      expect(row.text()).not.toContain('no longer');
      expect(row.text()).toContain(`since ${dateOf(Since)}`);
    }
  });

  it('keeps the removed-source words for a section the workspace no longer holds', () => {
    const [row] = rowsOf(show([subscriptionOf('s1', { pipelineId: 'gone' })]));
    expect(row!.text()).toContain('A source no longer in this workspace');
    expect(row!.find('[data-selection]').exists()).toBe(false);
  });
});

describe('subscribers page while loading', () => {
  it('says the lists are loading until the first read lands, then that they are empty', async () => {
    const wrapper = show([], { loaded: false, tenants: [] });
    expect(wrapper.text()).toContain('Loading subscribers…');
    expect(wrapper.text()).toContain('Loading subscriptions…');
    expect(wrapper.text()).not.toContain('No subscribers yet.');
    expect(wrapper.text()).not.toContain('No subscriptions in this workspace.');

    (session.loaded as unknown as { value: boolean }).value = true;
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
    const wrapper = show([], { loaded: false });
    expect(wrapper.get('[aria-label="Subscribers"]').text()).toContain('Events');
    expect(wrapper.text()).toContain('Loading subscriptions…');
  });
});

describe('subscribers cards', () => {
  it('pad both cards through the SDK card step', () => {
    const wrapper = show([]);
    const cards = wrapper.findAll('h2').map((heading) => heading.element.parentElement!);
    expect(cards).toHaveLength(2);
    for (const card of cards) {
      expect([...card.classList]).toContain('p-6');
      expect([...card.classList]).not.toContain('p-5');
      expect([...card.classList]).not.toContain('sm:p-6');
    }
  });
});
