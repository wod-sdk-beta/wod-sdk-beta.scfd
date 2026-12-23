import { DOMWrapper, flushPromises, mount, type VueWrapper } from '@vue/test-utils';
import { afterEach, describe, expect, it } from 'vitest';
import { defineComponent, h } from 'vue';
import ScfdConsoleProvider from '../src/admin/scfdConsole/ScfdConsoleProvider.vue';
import ContentPublishersDialog from '../src/admin/scfdConsole/ContentPublishersDialog.vue';
import ContentSourceSettingsTab from '../src/admin/scfdConsole/ContentSourceSettingsTab.vue';
import type { ScfdConsole } from '../src/admin/scfdConsole/ScfdConsole';
import type { ContentPublisherModel, ContentSourceOverviewModel } from '../src/contracts';
import { createScfdClient } from '../src/kit';

const teplo: ContentPublisherModel = {
  id: 'publisher-teplo',
  key: 'teplo',
  name: 'Teplo',
  description: 'Markets and festivals of local brands.',
  createdAt: '2026-11-10T08:00:00Z',
  updatedAt: '2026-11-10T08:00:00Z',
};
const source: ContentSourceOverviewModel = {
  contentSourceId: 'source-1',
  isAvailable: true,
  name: 'Bakery site',
  key: 'bakery_example',
  platformInstanceType: 'other',
  contentSourceStatus: 'active',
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
      if (path === '/api/content-publishers') {
        if (method !== 'GET') posted.push(method);
        return Response.json({ data: [teplo] });
      }
      if (path === '/api/content-sources/source-1' && method === 'PUT') {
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
              ? [h(ContentPublishersDialog, { open: true }), h(ContentSourceSettingsTab, { source })]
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
});
