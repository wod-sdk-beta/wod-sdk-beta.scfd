import { defineComponent, h, shallowRef, type PropType } from 'vue';
import { flushPromises, mount } from '@vue/test-utils';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { Card, Table } from '@wod-sdk-beta/fe/presentation/display';
import type { ScfdConsole } from '../src/admin/scfdConsole/ScfdConsole';
import type { PipelineDiscoveryModel } from '../src/contracts/PipelineStagesModel';
import PipelineDiscoveries from '../src/admin/scfdConsole/PipelineDiscoveries.vue';
import { ChoicePicker } from '../src/to-extract/presentation/forms/choicePicker';
import { agoOf, clockOf, dateTimeOf } from '../src/admin/scfdConsole/DateWords';

let session: ScfdConsole;
vi.mock('../src/admin/scfdConsole/ScfdConsole', () => ({ useScfdConsole: () => session }));
const wrappers: ReturnType<typeof mount>[] = [];
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
  window.history.replaceState(null, '', '/');
});

/** Renders a link with the place it names, so a test can read where it goes. */
const LinkStub = defineComponent({
  props: { to: { type: Object as PropType<Record<string, unknown>>, required: true } },
  setup(props, { slots }) {
    return () => h('a', { 'data-to': JSON.stringify(props.to) }, slots.default?.());
  },
});

const discoveryOf = (id: string, fields: Partial<PipelineDiscoveryModel> = {}): PipelineDiscoveryModel => ({
  id,
  externalKey: `key-${id}`,
  url: `https://example.test/${id}`,
  lastSeenAtUtc: '2026-11-29T10:15:00Z',
  catalogUrl: 'https://example.test/catalog?page=2',
  status: 'captured',
  nextDetailAtUtc: '2026-11-30T12:00:00Z',
  ...fields,
});

async function show(rows: readonly PipelineDiscoveryModel[]) {
  const discoveries = vi.fn(() => Promise.resolve({ ok: true, value: { data: rows, next: '', hasMore: false } }));
  session = { client: shallowRef({ pipelineStages: { discoveries } }) } as unknown as ScfdConsole;
  const wrapper = mount(PipelineDiscoveries, {
    props: { contentSourceId: 'olx', pipelineId: 'p1' },
    global: { stubs: { ConsoleLink: LinkStub } },
  });
  wrappers.push(wrapper);
  await flushPromises();
  return { wrapper, discoveries };
}
const rowOf = (wrapper: ReturnType<typeof mount>, id: string) => wrapper.get(`[data-discovery="${id}"]`);

describe('discoveries', () => {
  it('pages by the cursor the server gave, forward and back, and starts over on another filter', async () => {
    const pages: Record<string, { data: PipelineDiscoveryModel[]; next: string; hasMore: boolean }> = {
      first: { data: [discoveryOf('d1')], next: 'c1', hasMore: true },
      c1: { data: [discoveryOf('d2')], next: 'c2', hasMore: true },
      c2: { data: [discoveryOf('d3')], next: 'c3', hasMore: false },
    };
    const discoveries = vi.fn((...[, cursor]: [string, string | undefined, number, string?, AbortSignal?]) =>
      Promise.resolve({ ok: true, value: pages[cursor ?? 'first']! }),
    );
    session = { client: shallowRef({ pipelineStages: { discoveries } }) } as unknown as ScfdConsole;
    const wrapper = mount(PipelineDiscoveries, {
      props: { contentSourceId: 'olx', pipelineId: 'p1' },
      global: { stubs: { ConsoleLink: LinkStub } },
    });
    wrappers.push(wrapper);
    await flushPromises();
    const button = (name: string) => wrapper.findAll('button').find((item) => item.text() === name)!;
    const press = async (name: string) => {
      await button(name).trigger('click');
      await flushPromises();
    };
    const asked = () => discoveries.mock.lastCall!.slice(0, 4);

    expect(asked()).toEqual(['p1', undefined, 50, undefined]);
    expect(button('Previous').attributes('disabled')).toBeDefined();
    await press('Next');
    expect(asked()).toEqual(['p1', 'c1', 50, undefined]);
    await press('Next');
    expect(asked()).toEqual(['p1', 'c2', 50, undefined]);
    expect(wrapper.find('[data-discovery="d3"]').exists()).toBe(true);
    expect(button('Next').attributes('disabled')).toBeDefined();
    await press('Previous');
    expect(asked()).toEqual(['p1', 'c1', 50, undefined]);
    wrapper.getComponent(ChoicePicker).vm.$emit('update:modelValue', 'failed');
    await flushPromises();
    expect(asked()).toEqual(['p1', undefined, 50, 'failed']);
  });

  it('keeps the state filter in the address, and starts over when Back brings another one', async () => {
    window.history.replaceState(null, '', '/?status=pending');
    const discoveries = vi.fn((...[, cursor]: [string, string | undefined, number, string?, AbortSignal?]) =>
      Promise.resolve({ ok: true, value: { data: [discoveryOf(cursor ?? 'first')], next: 'c1', hasMore: true } }),
    );
    session = { client: shallowRef({ pipelineStages: { discoveries } }) } as unknown as ScfdConsole;
    const wrapper = mount(PipelineDiscoveries, {
      props: { contentSourceId: 'olx', pipelineId: 'p1' },
      global: { stubs: { ConsoleLink: LinkStub } },
    });
    wrappers.push(wrapper);
    await flushPromises();
    const asked = () => discoveries.mock.calls.map((call) => [call[1], call[3]]);
    expect(asked()).toEqual([[undefined, 'pending']]);

    wrapper.getComponent(ChoicePicker).vm.$emit('update:modelValue', 'failed');
    await flushPromises();
    expect(window.location.search).toBe('?status=failed');
    await wrapper
      .findAll('button')
      .find((item) => item.text() === 'Next')!
      .trigger('click');
    await flushPromises();

    window.history.replaceState(null, '', '/?status=pending');
    window.dispatchEvent(new PopStateEvent('popstate'));
    await flushPromises();
    expect(asked().slice(1)).toEqual([
      [undefined, 'failed'],
      ['c1', 'failed'],
      [undefined, 'pending'],
    ]);
  });

  it('starts another section on its first page, never with the cursor of the section before', async () => {
    const discoveries = vi.fn((...[, cursor]: [string, string | undefined, number, string?, AbortSignal?]) =>
      Promise.resolve({ ok: true, value: { data: [discoveryOf(cursor ?? 'first')], next: 'c1', hasMore: true } }),
    );
    session = { client: shallowRef({ pipelineStages: { discoveries } }) } as unknown as ScfdConsole;
    const wrapper = mount(PipelineDiscoveries, {
      props: { contentSourceId: 'olx', pipelineId: 'p1' },
      global: { stubs: { ConsoleLink: LinkStub } },
    });
    wrappers.push(wrapper);
    await flushPromises();
    const button = (name: string) => wrapper.findAll('button').find((item) => item.text() === name)!;
    await button('Next').trigger('click');
    await flushPromises();

    await wrapper.setProps({ pipelineId: 'p2' });
    await flushPromises();
    expect(discoveries.mock.calls.map((call) => call.slice(0, 2))).toEqual([
      ['p1', undefined],
      ['p1', 'c1'],
      ['p2', undefined],
    ]);
    expect(button('Previous').attributes('disabled')).toBeDefined();
  });

  it('is one content card holding an SDK table that stacks below md', async () => {
    const { wrapper } = await show([discoveryOf('d1')]);
    const card = wrapper.getComponent(Card);
    expect(card.props()).toMatchObject({ padding: 'xl', radius: '2xl' });
    const table = wrapper.getComponent(Table);
    expect(table.props()).toMatchObject({ phoneLayout: 'stack', stackBreakpoint: 'md' });
    // `ConsoleLooks.browser.ts` shows the table fill its card; `Pages.browser.ts` that nothing runs sideways.
    expect(wrapper.find('table').exists()).toBe(true);
  });

  it('names an untitled post as such, never by its external key', async () => {
    const { wrapper } = await show([
      discoveryOf('linked', { postId: 'post-1' }),
      discoveryOf('open'),
      discoveryOf('titled', { title: 'Two rooms, Chilonzor' }),
    ]);
    expect(rowOf(wrapper, 'linked').text()).toContain('Untitled post');
    expect(rowOf(wrapper, 'linked').text()).not.toContain('key-linked');
    expect(JSON.parse(rowOf(wrapper, 'linked').get('a[data-to]').attributes('data-to')!)).toEqual({
      kind: 'source',
      id: 'olx',
      post: 'post-1',
    });
    const external = rowOf(wrapper, 'open').get('a[href="https://example.test/open"]');
    expect(external.text()).toBe('Untitled post');
    expect(external.attributes()).toMatchObject({ target: '_blank', rel: 'noopener noreferrer' });
    expect(rowOf(wrapper, 'titled').text()).toContain('Two rooms, Chilonzor');
  });

  it('links only web addresses: a javascript: post or catalog URL shows as plain text', async () => {
    const { wrapper } = await show([
      discoveryOf('bad', { url: 'javascript:alert(1)', catalogUrl: 'javascript:alert(2)', title: 'Studio' }),
    ]);
    const row = rowOf(wrapper, 'bad');
    expect(row.findAll('a')).toHaveLength(0);
    expect(row.html()).not.toContain('javascript:');
    expect(row.text()).toContain('Studio');
    expect(row.text()).toContain('Page');
  });

  it('shows when a post was last seen and published in the console date format, its age on hover', async () => {
    const published = '2026-11-20T08:00:00Z';
    const { wrapper } = await show([discoveryOf('d1', { publishedAtUtc: published })]);
    const times = rowOf(wrapper, 'd1').findAll('time');
    const seen = times.find((time) => time.attributes('datetime') === '2026-11-29T10:15:00Z')!;
    expect(seen.text()).toBe(dateTimeOf('2026-11-29T10:15:00Z'));
    expect(seen.attributes('title')).toBe(agoOf('2026-11-29T10:15:00Z'));
    const posted = times.find((time) => time.attributes('datetime') === published)!;
    expect(posted.text()).toBe(dateTimeOf(published));
  });

  it('shows the state as a toned lowercase pill, with the next capture of a pending post', async () => {
    const { wrapper } = await show([
      discoveryOf('wait', { status: 'pending' }),
      discoveryOf('done', { status: 'captured' }),
      discoveryOf('bad', { status: 'failed' }),
      discoveryOf('gone', { status: 'gone' }),
    ]);
    const pill = (id: string) => rowOf(wrapper, id).get('[data-discovery-state]');
    expect(pill('wait').attributes('data-variant')).toBe('info');
    expect(pill('done').attributes('data-variant')).toBe('success');
    expect(pill('bad').attributes('data-variant')).toBe('danger');
    expect(pill('gone').attributes('data-variant')).toBe('neutral');
    expect(pill('done').text()).toBe('captured');
    expect(rowOf(wrapper, 'wait').text()).toContain(`next capture ${clockOf('2026-11-30T12:00:00Z')}`);
    expect(rowOf(wrapper, 'done').text()).not.toContain('next capture');
  });
});
