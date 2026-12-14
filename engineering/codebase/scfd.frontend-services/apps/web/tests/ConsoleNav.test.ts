import { flushPromises, mount } from '@vue/test-utils';
import type { ContentPublisherModel, ContentSourceOverviewModel } from '@wod-sdk-beta/fe-scfd/contracts';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { ref } from 'vue';
import { createMemoryHistory, createRouter } from 'vue-router';
import ConsoleNav from '../src/presentation/shell/ConsoleNav.vue';

type Overview = Pick<
  ContentSourceOverviewModel,
  'contentSourceId' | 'name' | 'platformInstanceType' | 'contentPublisherId' | 'sections'
>;
type Publisher = Pick<ContentPublisherModel, 'id' | 'name'>;

/** The console's sources and publishers the mocked session serves. */
const world = vi.hoisted(() => ({ overviews: [] as Overview[], publishers: [] as Publisher[] }));

vi.mock('@wod-sdk-beta/fe-scfd/admin', async (importOriginal) => ({
  ...(await importOriginal<object>()),
  useScfdConsole: () => ({
    client: ref(null),
    focusedPipelineId: ref(''),
    overviews: ref(world.overviews),
    overviewOf: (id: string) => world.overviews.find((item) => item.contentSourceId === id),
    publisherOf: (id?: string) => world.publishers.find((item) => item.id === id),
    pipelineOf: () => undefined,
    sectionLabel: () => 'Section',
    can: () => false,
    canOperate: ref(false),
    availableCount: ref(0),
    tenants: ref([]),
  }),
}));

const wrappers: ReturnType<typeof mount>[] = [];

afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
  document.body.innerHTML = '';
  world.overviews = [];
  world.publishers = [];
});

/** Mounts the sidebar on a source's page. */
async function sidebarAt(id: string) {
  const page = { render: () => null };
  const router = createRouter({
    history: createMemoryHistory(),
    routes: ['home', 'sources', 'source', 'available', 'pipelines', 'subscribers', 'subjects', 'access'].map(
      (name) => ({
        path: name === 'source' ? '/sources/:id' : `/${name}`,
        name,
        component: page,
      }),
    ),
  });
  await router.push(`/sources/${id}`);
  await router.isReady();
  const wrapper = mount(ConsoleNav, { attachTo: document.body, global: { plugins: [router] } });
  wrappers.push(wrapper);
  await flushPromises();
  return wrapper;
}

const overview = (contentPublisherId: string): Overview => ({
  contentSourceId: 'afisha-site',
  name: 'Afisha.uz',
  platformInstanceType: 'other',
  contentPublisherId,
  sections: [],
});

describe('console sidebar sections', () => {
  it('puts Home first with no heading row, and heads every other section', async () => {
    const wrapper = await sidebarAt('afisha-site');
    const sections = wrapper.get('nav[aria-label="Console"] > ul').findAll(':scope > li');
    expect(sections[0]!.find('a').text()).toBe('Home');
    expect(sections[0]!.findAll(':scope > div')).toHaveLength(0);
    expect(wrapper.text()).not.toContain('Overview');
    expect(sections.slice(1).map((section) => section.get(':scope > div').text())).toEqual([
      'Collect',
      'Deliver',
      'System',
    ]);
  });
});

describe('console sidebar tree', () => {
  it('prints the group by its name, and Other for a source with no group', async () => {
    world.publishers = [{ id: 'teplo', name: 'Teplo Home Bakery' }];
    world.overviews = [overview('teplo')];
    expect((await sidebarAt('afisha-site')).get('a[href="/sources#publisher-teplo"]').text()).toBe('Teplo Home Bakery');
    world.overviews = [overview('missing')];
    expect((await sidebarAt('afisha-site')).get('a[href="/sources#publisher-other"]').text()).toBe('Other');
  });
});
