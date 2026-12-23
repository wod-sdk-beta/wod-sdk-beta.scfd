import { flushPromises, mount } from '@vue/test-utils';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { ref } from 'vue';
import { createMemoryHistory, createRouter } from 'vue-router';
import AppLayout from '../src/bootstrap/AppLayout.vue';
import ConsoleTrail from '../src/presentation/shell/ConsoleTrail.vue';
import { phoneTrailOf } from '../src/presentation/shell/PhoneTitle';

vi.mock('@wod-sdk-beta/fe-scfd/admin', async (importOriginal) => ({
  ...(await importOriginal<object>()),
  useScfdConsole: () => ({
    overviews: ref([
      { contentSourceId: 's', name: 'Olx Tashkent', platformInstanceType: 'other', contentPublisherId: 'g' },
    ]),
    overviewOf: () => ({
      contentSourceId: 's',
      name: 'Olx Tashkent',
      platformInstanceType: 'other',
      contentPublisherId: 'g',
    }),
    publisherOf: () => ({ id: 'g', name: 'Marketplaces' }),
    pipelineOf: () => undefined,
    pipelineLabel: () => 'Pipeline',
    pageTitle: ref('A post'),
  }),
}));

const wrappers: ReturnType<typeof mount>[] = [];

afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
  document.body.innerHTML = '';
});

const crumbs = [{ label: 'Sources', href: '/sources' }, { label: 'Olx' }];
const group = { label: 'OLX', href: '/sources#publisher-olx', glyph: 'publisher' as const, title: 'OLX Group' };
const website = { label: 'Website', href: '/sources/olx', glyph: 'site' as const, title: 'Olx Tashkent' };

/** A router over memory history that knows the given route names. */
function routerOf(names: string[]) {
  return createRouter({
    history: createMemoryHistory(),
    routes: names.map((name) => ({ path: `/${name}`, name, component: { render: () => null } })),
  });
}

describe('console trail', () => {
  it('shows the breadcrumb outside the phone class and a plain item as the phone title on it', async () => {
    const router = routerOf(['sources']);
    const wrapper = mount(ConsoleTrail, {
      props: { crumbs, phoneCrumbs: [{ label: 'Olx' }] },
      global: { plugins: [router] },
    });
    wrappers.push(wrapper);
    expect(wrapper.get('nav').classes()).toEqual(expect.arrayContaining(['phone:hidden', 'flex-1']));
    const title = wrapper.get('p');
    expect(title.text()).toBe('Olx');
    expect(title.classes()).toEqual(expect.arrayContaining(['not-phone:hidden', 'truncate', 'flex-1']));
  });

  it('hands a plain click on a trail link to the router and leaves a modified click alone', async () => {
    const wrapper = mount(ConsoleTrail, { props: { crumbs, phoneCrumbs: [{ label: 'Olx' }] } });
    wrappers.push(wrapper);
    const link = wrapper.get('a[href="/sources"]');
    await link.trigger('click');
    expect(wrapper.emitted('navigate')).toEqual([['/sources']]);
    await link.trigger('click', { ctrlKey: true });
    expect(wrapper.emitted('navigate')).toHaveLength(1);
  });
});

describe('phone trail', () => {
  const root = { label: 'Sources', href: '/sources' };
  it('shows the group and the source on a source page or tab, never the root or the tab', () => {
    const current = { label: 'Website', glyph: 'site' as const, title: 'Olx Tashkent' };
    expect(phoneTrailOf({ routeName: 'source', crumbs: [root, group, current] })).toEqual([group, current]);
    expect(phoneTrailOf({ routeName: 'source-posts', crumbs: [root, group, website, { label: 'Posts' }] })).toEqual([
      group,
      website,
    ]);
  });
  it('shows the source alone, with its glyph, when it has no group', () => {
    const loose = { label: 'Haven Wiki', href: '/sources/haven', glyph: 'site' as const };
    expect(phoneTrailOf({ routeName: 'source-posts', crumbs: [root, loose, { label: 'Posts' }] })).toEqual([loose]);
  });
  it('shows the linked source and the post title on a post page', () => {
    const trail = [root, group, website, { label: 'Posts', href: '/sources/olx/posts' }, { label: 'Post' }];
    expect(phoneTrailOf({ routeName: 'source-post', postTitle: 'Flat', crumbs: trail })).toEqual([
      website,
      { label: 'Flat' },
    ]);
    expect(phoneTrailOf({ routeName: 'source-processed-post', crumbs: trail })).toEqual([website, { label: 'Post' }]);
  });
  it('shows the last crumb, plain, elsewhere and nothing without a trail', () => {
    expect(phoneTrailOf({ routeName: 'home', crumbs: [{ label: 'Home' }] })).toEqual([{ label: 'Home' }]);
    expect(
      phoneTrailOf({ routeName: 'pipeline-stage', crumbs: [{ label: 'A', href: '/a' }, { label: 'Fetch' }] }),
    ).toEqual([{ label: 'Fetch' }]);
    expect(phoneTrailOf({ routeName: 'x', crumbs: [] })).toEqual([]);
  });
});

describe('console trail on a phone', () => {
  it('draws glyph crumbs with one separator, the group a link and the source the current page', async () => {
    const wrapper = mount(ConsoleTrail, { props: { crumbs, phoneCrumbs: [group, website] } });
    wrappers.push(wrapper);
    const nav = wrapper.get('nav.not-phone\\:hidden');
    expect(nav.attributes('aria-label')).toBe('Breadcrumb');
    expect(nav.findAll('li[aria-hidden="true"]')).toHaveLength(1);
    const items = nav.findAll('li:not([aria-hidden])');
    expect(items.map((item) => item.text())).toEqual(['OLX', 'Website']);
    const link = items[0]!.get('a');
    expect(link.attributes('href')).toBe('/sources#publisher-olx');
    // An earlier crumb keeps its words up to 40% of the bar; the current page takes the rest and trims.
    expect(items[0]!.classes()).toEqual(expect.arrayContaining(['shrink-0', 'max-w-[40%]']));
    expect(items[1]!.classes()).toEqual(expect.arrayContaining(['min-w-0', 'shrink']));
    expect(items[1]!.find('a').exists()).toBe(false);
    expect(items[1]!.get('[aria-current="page"]').text()).toBe('Website');
    expect(wrapper.find('p.not-phone\\:hidden').exists()).toBe(false);
    await link.trigger('click');
    expect(wrapper.emitted('navigate')).toEqual([['/sources#publisher-olx']]);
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
    expect(row.find('[data-gallery]').exists()).toBe(true);
    const barEnd = wrapper.findAll('[data-gallery]').filter((node) => !row.element.contains(node.element));
    expect(barEnd).toHaveLength(1);
    expect(barEnd[0]?.element.parentElement?.classList.contains('phone:hidden')).toBe(true);
    const phone = wrapper.get('nav.not-phone\\:hidden');
    expect(phone.findAll('li:not([aria-hidden])').map((item) => item.text())).toEqual(['Marketplaces', 'Website']);
  });
});
