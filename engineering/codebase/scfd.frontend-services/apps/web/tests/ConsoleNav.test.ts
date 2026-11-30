import { flushPromises, mount } from '@vue/test-utils';
import type { SourceGroupModel, SourceOverviewModel } from '@wow-two-beta/fe-harvest/contracts';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { ref } from 'vue';
import { createMemoryHistory, createRouter } from 'vue-router';
import ConsoleNav from '../src/presentation/shell/ConsoleNav.vue';

type Overview = Pick<SourceOverviewModel, 'sourceId' | 'name' | 'family' | 'groupId' | 'sections'>;
type Group = Pick<SourceGroupModel, 'id' | 'name' | 'shortName'>;

/** The console's sources and groups the mocked session serves. */
const world = vi.hoisted(() => ({ overviews: [] as Overview[], groups: [] as Group[] }));

vi.mock('@wow-two-beta/fe-harvest/admin', async (importOriginal) => ({
  ...(await importOriginal<object>()),
  useHarvestConsole: () => ({
    containerId: ref('c'),
    focusedPipelineId: ref(''),
    overviews: ref(world.overviews),
    overviewOf: (id: string) => world.overviews.find((item) => item.sourceId === id),
    groupOf: (id?: string) => world.groups.find((item) => item.id === id),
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
  world.groups = [];
});

/** Mounts the sidebar on a source's page. */
async function sidebarAt(id: string) {
  const page = { render: () => null };
  const router = createRouter({
    history: createMemoryHistory(),
    routes: ['home', 'sources', 'source', 'available', 'pipelines', 'subscribers', 'entities', 'access'].map(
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

const overview = (groupId: string): Overview => ({
  sourceId: 'afisha-site',
  name: 'Afisha.uz',
  family: 'site',
  groupId,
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
  it('prints the group by its short name', async () => {
    world.groups = [{ id: 'afisha', name: 'Afisha Media Group', shortName: 'Afisha' }];
    world.overviews = [overview('afisha')];
    const link = (await sidebarAt('afisha-site')).get('a[href="/sources#group-afisha"]');
    expect(link.text()).toBe('Afisha');
  });

  it('prints the full name when the group has no short name, and Other for a source with no group', async () => {
    world.groups = [{ id: 'teplo', name: 'Teplo Home Bakery', shortName: null }];
    world.overviews = [overview('teplo')];
    expect((await sidebarAt('afisha-site')).get('a[href="/sources#group-teplo"]').text()).toBe('Teplo Home Bakery');
    world.overviews = [overview('missing')];
    expect((await sidebarAt('afisha-site')).get('a[href="/sources#group-other"]').text()).toBe('Other');
  });
});
