import { DOMWrapper, flushPromises, mount, type VueWrapper } from '@vue/test-utils';
import { afterEach, describe, expect, it } from 'vitest';
import { defineComponent, h } from 'vue';
import ChoicePicker from '../src/admin/scfdConsole/ChoicePicker.vue';
import ScfdConsoleProvider from '../src/admin/scfdConsole/ScfdConsoleProvider.vue';
import PostPublishersDialog from '../src/admin/scfdConsole/PostPublishersDialog.vue';
import PostSourceSettingsTab from '../src/admin/scfdConsole/PostSourceSettingsTab.vue';
import type { ScfdConsole } from '../src/admin/scfdConsole/ScfdConsole';
import type { PostPublisherModel, PostSourceOverviewModel } from '../src/contracts';
import { createScfdClient } from '../src/kit';

const teplo: PostPublisherModel = {
  id: 'publisher-teplo',
  key: 'teplo',
  name: 'Teplo',
  description: 'Markets and festivals of local brands.',
  isRegistered: true,
  createdAt: '2026-11-10T08:00:00Z',
  updatedAt: '2026-11-10T08:00:00Z',
};
const source: PostSourceOverviewModel = {
  postSourceId: 'source-1',
  name: 'Bakery site',
  key: 'bakery_example',
  type: 'web',
  url: 'https://bakery.example/',
  readMethod: 'page',
  status: 'healthy',
  newPostsDaily: [],
  sections: [],
  health: { hostKey: 'bakery.example', minDelayMs: 5000, consecutiveFailures: 0 },
};

const wrappers: VueWrapper[] = [];
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
  document.body.innerHTML = '';
});

/** Mounts the Publishers dialog and a source's Settings in one session over a pool holding Teplo. */
async function mountPublisherViews() {
  const posted: string[] = [];
  const filed: unknown[] = [];
  const client = createScfdClient({
    fetch: async (input, init) => {
      const path = new URL(String(input), 'https://console.example').pathname;
      const method = init?.method ?? 'GET';
      if (path === '/api/post-publishers') {
        if (method !== 'GET') posted.push(method);
        return Response.json({ data: [teplo] });
      }
      if (path === '/api/post-sources/source-1' && method === 'PUT') {
        filed.push(JSON.parse(String(init?.body)));
        return Response.json({ data: { id: 'source-1', key: 'bakery_example' } });
      }
      return Response.json({ data: [] });
    },
  });
  const Host = defineComponent({
    setup: () => () =>
      h(
        ScfdConsoleProvider,
        { client },
        {
          default: (slot: { session: ScfdConsole }) =>
            slot.session.connected.value
              ? [h(PostPublishersDialog, { open: true }), h(PostSourceSettingsTab, { source })]
              : [],
        },
      ),
  });
  const wrapper = mount(Host, { attachTo: document.body });
  wrappers.push(wrapper);
  await flushPromises();
  return { wrapper, body: new DOMWrapper(document.body), posted, filed };
}

describe('Publishers in the console', () => {
  it('are listed in the dialog and offered by no creation form', async () => {
    const { body, posted } = await mountPublisherViews();

    expect(body.get('[role="dialog"] [aria-label="Publishers"]').text()).toContain('Teplo');
    expect(body.find('form[aria-label="New publisher"]').exists()).toBe(false);
    expect(body.text()).not.toContain('New publisher');
    expect(posted).toEqual([]);
  });

  it('are picked on a source’s Settings, which files the source under the choice', async () => {
    const { wrapper, filed } = await mountPublisherViews();
    const propsOf = (one: VueWrapper) => one.props() as { label: string; choices: readonly unknown[] };
    const picker = (wrapper.findAllComponents(ChoicePicker) as unknown as VueWrapper[]).find(
      (one) => propsOf(one).label === 'Publisher',
    )!;

    expect(propsOf(picker).choices).toEqual([{ value: teplo.id, label: teplo.name }]);
    picker.vm.$emit('update:modelValue', teplo.id);
    await flushPromises();

    expect(filed).toEqual([{ postPublisherId: teplo.id }]);
  });
});
