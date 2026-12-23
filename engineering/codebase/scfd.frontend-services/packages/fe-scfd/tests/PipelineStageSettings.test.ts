import { DOMWrapper, flushPromises, mount, type VueWrapper } from '@vue/test-utils';
import { ApiFailureFactory } from '@wod-sdk-beta/fe/foundation/http';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { ref, shallowRef } from 'vue';
import type { ScfdConsole } from '../src/admin/scfdConsole/ScfdConsole';
import PipelineStageSettings from '../src/admin/scfdConsole/PipelineStageSettings.vue';
import type { PipelineStageModel } from '../src/contracts/PipelineStagesModel';

let session: ScfdConsole;
vi.mock('../src/admin/scfdConsole/ScfdConsole', () => ({ useScfdConsole: () => session }));
const wrappers: VueWrapper[] = [];
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
});

const stage: PipelineStageModel = {
  type: 'postPreviewCapture',
  isAvailable: true,
  options: { batchSize: 5 },
  runs: [],
};

describe('stage settings', () => {
  it('fits a 320px phone: the title stops before the close button and no picker widens its column', async () => {
    session = { client: shallowRef(null), canOperate: ref(true) } as unknown as ScfdConsole;
    const wrapper = mount(PipelineStageSettings, {
      props: { pipelineId: 'pipeline-1', stage },
      attachTo: document.body,
    });
    wrappers.push(wrapper);
    await wrapper.get('button[aria-label="Schedule for Post Preview Capture"]').trigger('click');
    const dialog = await vi.waitFor(() => new DOMWrapper(document.body).get('[role="dialog"]'));

    expect(dialog.get('h2').classes()).toContain('pr-8');
    const walk = dialog.get('button[aria-label="Walk"]').element;
    for (let box = walk.parentElement!; box.tagName !== 'DIV' || !box.querySelector('form'); box = box.parentElement!) {
      if (box.classList.contains('grid')) expect(box.classList).toContain('grid-cols-1');
    }
  });

  it("shows the server's own reason when a save is refused", async () => {
    const failure = ApiFailureFactory.create(
      'http',
      { status: 409, headers: new Headers() },
      { title: 'Refused', status: 409, detail: 'Enable this source first' },
    );
    session = {
      client: shallowRef({ pipelineStages: { save: vi.fn(async () => ({ ok: false, failure })) } }),
      canOperate: ref(true),
      writeStage: (write: (api: unknown, signal: AbortSignal) => unknown) =>
        write(session.client.value, new AbortController().signal),
    } as unknown as ScfdConsole;
    const wrapper = mount(PipelineStageSettings, {
      props: { pipelineId: 'pipeline-1', stage },
      attachTo: document.body,
    });
    wrappers.push(wrapper);
    await wrapper.get('button[aria-label="Schedule for Post Preview Capture"]').trigger('click');
    const dialog = await vi.waitFor(() => new DOMWrapper(document.body).get('[role="dialog"]'));
    await dialog.get('form').trigger('submit');
    await flushPromises();
    expect(dialog.get('[role="alert"]').text()).toBe('Enable this source first');
  });
});
