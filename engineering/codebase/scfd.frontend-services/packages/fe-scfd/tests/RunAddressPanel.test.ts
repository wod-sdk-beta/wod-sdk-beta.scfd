import { flushPromises, mount } from '@vue/test-utils';
import { ApiFailureFactory } from '@wod-sdk-beta/fe/foundation/http';
import { ResultExtensions } from '@wod-sdk-beta/fe/foundation/results';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { defineComponent, h, shallowRef, type PropType } from 'vue';
import RunAddressPanel from '../src/admin/scfdConsole/RunAddressPanel.vue';
import type { ScfdConsole } from '../src/admin/scfdConsole/ScfdConsole';

let session: ScfdConsole;
vi.mock('../src/admin/scfdConsole/ScfdConsole', () => ({ useScfdConsole: () => session }));

/** Renders a link with the place it names, so a test can read where it goes. */
const LinkStub = defineComponent({
  props: { to: { type: Object as PropType<Record<string, unknown>>, required: true } },
  setup(props, { slots }) {
    return () => h('a', { 'data-to': JSON.stringify(props.to) }, slots.default?.());
  },
});

const run = vi.fn();
const go = vi.fn();
let canRead = true;
let unmount = () => {};

beforeEach(() => {
  canRead = true;
  run.mockImplementation(async (id: string) => ResultExtensions.ok({ id, pipelineId: `pipeline of ${id}` }));
  session = {
    client: shallowRef({ pipelineStages: { run } }),
    navigation: shallowRef({ go }),
    can: () => canRead,
  } as unknown as ScfdConsole;
});
afterEach(() => {
  unmount();
  for (const mock of [run, go]) mock.mockReset();
});

async function open(runId: string) {
  const wrapper = mount(RunAddressPanel, { props: { runId }, global: { stubs: { ConsoleLink: LinkStub } } });
  unmount = () => wrapper.unmount();
  await flushPromises();
  return wrapper;
}

describe('the address of a run', () => {
  it('opens the page of the run in its pipeline, in place of itself', async () => {
    const wrapper = await open('run-1');
    const pageOf = (id: string) => [{ kind: 'pipeline', id: `pipeline of ${id}`, run: id }, { isReplacing: true }];
    expect(go.mock.calls).toEqual([pageOf('run-1')]);

    await wrapper.setProps({ runId: 'run-2' });
    await flushPromises();
    expect(go.mock.calls).toEqual([pageOf('run-1'), pageOf('run-2')]);
  });

  it('says when there is no such run, with a way to the pipelines', async () => {
    run.mockResolvedValue(ResultExtensions.fail(ApiFailureFactory.create('http', new Response(null, { status: 404 }))));
    const wrapper = await open('nobody');
    expect(wrapper.text()).toContain('Run not found');
    expect(JSON.parse(wrapper.get('a').attributes('data-to')!)).toEqual({ kind: 'pipelines' });
    expect(wrapper.find('button').exists()).toBe(false);
    expect(go).not.toHaveBeenCalled();
  });

  it('offers another try after a failed read, and opens the run once that lands', async () => {
    run.mockResolvedValueOnce(
      ResultExtensions.fail(ApiFailureFactory.create('http', new Response(null, { status: 503 }))),
    );
    const wrapper = await open('run-1');
    expect(wrapper.text()).toContain('could not be loaded');
    expect(wrapper.text()).not.toContain('Run not found');
    await wrapper.get('button').trigger('click');
    await flushPromises();
    expect(go).toHaveBeenCalledOnce();
  });

  it('asks nothing for a reader who may not see runs', async () => {
    canRead = false;
    const wrapper = await open('run-1');
    expect(wrapper.text()).toContain('This session cannot read pipelines.');
    expect(run).not.toHaveBeenCalled();
  });
});
