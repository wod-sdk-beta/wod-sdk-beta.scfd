import { flushPromises, mount } from '@vue/test-utils';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { defineComponent, h, ref } from 'vue';
import { createMemoryHistory, createRouter } from 'vue-router';
import AppLayout from '../src/bootstrap/AppLayout.vue';
import ConsoleTrail from '../src/presentation/shell/ConsoleTrail.vue';
import { phoneTitleOf } from '../src/presentation/shell/PhoneTitle';

vi.mock('@wow-two-beta/fe-harvest/admin', async (importOriginal) => ({
  ...(await importOriginal<object>()),
  useHarvestConsole: () => ({
    overviews: ref([{ sourceId: 's', name: 'Olx Tashkent', family: 'site', groupId: 'g' }]),
    overviewOf: () => ({ sourceId: 's', name: 'Olx Tashkent', family: 'site', groupId: 'g' }),
    groupOf: () => ({ id: 'g', name: 'Marketplaces' }),
    pipelineOf: () => undefined,
    pipelineLabel: () => 'Pipeline',
    pageTitle: ref('A post'),
  }),
  ContainerSwitch: defineComponent({ name: 'ContainerSwitch', setup: () => () => h('div', { 'data-switch': '' }) }),
}));

const wrappers: ReturnType<typeof mount>[] = [];

afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
  document.body.innerHTML = '';
});

const crumbs = [{ label: 'Sources', href: '/sources' }, { label: 'Olx' }];

/** A router over memory history that knows the given route names. */
function routerOf(names: string[]) {
  return createRouter({
    history: createMemoryHistory(),
    routes: names.map((name) => ({ path: `/${name}`, name, component: { render: () => null } })),
  });
}

describe('console trail', () => {
  it('shows the breadcrumb outside the phone class and the phone title on it', async () => {
    const router = routerOf(['sources']);
    const wrapper = mount(ConsoleTrail, { props: { crumbs, phoneTitle: 'Olx' }, global: { plugins: [router] } });
    wrappers.push(wrapper);
    expect(wrapper.get('nav').classes()).toEqual(expect.arrayContaining(['phone:hidden', 'flex-1']));
    const title = wrapper.get('p');
    expect(title.text()).toBe('Olx');
    expect(title.classes()).toEqual(expect.arrayContaining(['not-phone:hidden', 'truncate', 'flex-1']));
  });

  it('hands a plain click on a trail link to the router and leaves a modified click alone', async () => {
    const wrapper = mount(ConsoleTrail, { props: { crumbs, phoneTitle: 'Olx' } });
    wrappers.push(wrapper);
    const link = wrapper.get('a[href="/sources"]');
    await link.trigger('click');
    expect(wrapper.emitted('navigate')).toEqual([['/sources']]);
    await link.trigger('click', { ctrlKey: true });
    expect(wrapper.emitted('navigate')).toHaveLength(1);
  });
});

describe('phone title', () => {
  const trail = [{ label: 'Sources' }, { label: 'Posts' }];
  it('names the source on a source tab, whatever the tab', () => {
    expect(phoneTitleOf({ routeName: 'source-posts', sourceName: 'Olx', crumbs: trail })).toBe('Olx');
    expect(phoneTitleOf({ routeName: 'source-posts', crumbs: trail })).toBe('Source');
  });
  it('names the post on a post page', () => {
    expect(phoneTitleOf({ routeName: 'source-post', sourceName: 'Olx', postTitle: 'Flat', crumbs: trail })).toBe(
      'Flat',
    );
    expect(phoneTitleOf({ routeName: 'source-processed-post', crumbs: trail })).toBe('Post');
  });
  it('uses the last crumb elsewhere and nothing without a trail', () => {
    expect(phoneTitleOf({ routeName: 'home', crumbs: [{ label: 'Overview' }, { label: 'Home' }] })).toBe('Home');
    expect(phoneTitleOf({ routeName: 'pipeline-stage', crumbs: [{ label: 'A' }, { label: 'Fetch' }] })).toBe('Fetch');
    expect(phoneTitleOf({ routeName: 'x', crumbs: [] })).toBe('');
  });
});

describe('console frame on a phone', () => {
  it('keeps the bar controls off the phone class and repeats them as a row above the page', async () => {
    const router = routerOf(['source-posts', 'source', 'sources', 'home']);
    await router.push('/source-posts');
    await router.isReady();
    const wrapper = mount(AppLayout, {
      attachTo: document.body,
      props: { appVersion: 'test', account: { name: 'Op' } },
      slots: { default: '<p>page</p>' },
      global: {
        plugins: [router],
        stubs: {
          ConsoleNav: true,
          PhoneNav: true,
          RoutePageHeader: true,
          GalleryViewSwitch: { template: '<i data-gallery />' },
        },
      },
    });
    wrappers.push(wrapper);
    await flushPromises();
    const row = wrapper.get('div.empty\\:hidden');
    expect(row.classes()).toEqual(expect.arrayContaining(['not-phone:hidden', 'empty:hidden']));
    expect(row.find('[data-switch]').exists()).toBe(true);
    expect(row.find('[data-gallery]').exists()).toBe(true);
    const barEnd = wrapper.findAll('[data-switch]').filter((node) => !row.element.contains(node.element));
    expect(barEnd).toHaveLength(1);
    expect(barEnd[0]?.element.parentElement?.classList.contains('phone:hidden')).toBe(true);
    expect(wrapper.get('p').text()).toBe('Olx Tashkent');
  });
});
