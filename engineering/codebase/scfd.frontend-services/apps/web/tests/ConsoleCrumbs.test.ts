import { flushPromises, mount } from '@vue/test-utils';
import type { SourceGroupModel, SourceOverviewModel } from '@wow-two-beta/fe-scfd/contracts';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { defineComponent, h, ref } from 'vue';
import { createMemoryHistory, createRouter } from 'vue-router';
import AppLayout from '../src/bootstrap/AppLayout.vue';
import ConsoleTrail from '../src/presentation/shell/ConsoleTrail.vue';
import { groupCrumbOf, showsNameBesideGlyph, sourceCrumbOf } from '../src/presentation/shell/ConsoleCrumbs';

type Overview = Pick<SourceOverviewModel, 'sourceId' | 'name' | 'family' | 'groupId'>;
type Group = Pick<SourceGroupModel, 'id' | 'name' | 'shortName'>;

/** The console's sources and groups the mocked session serves. */
const world = vi.hoisted(() => ({ overviews: [] as Overview[], groups: [] as Group[] }));

vi.mock('@wow-two-beta/fe-scfd/admin', async (importOriginal) => ({
  ...(await importOriginal<object>()),
  useScfdConsole: () => ({
    overviews: ref(world.overviews),
    overviewOf: (id: string) => world.overviews.find((item) => item.sourceId === id),
    groupOf: (id?: string) => world.groups.find((item) => item.id === id),
    pipelineOf: () => undefined,
    pipelineLabel: () => 'Pipeline',
    pageTitle: ref('A post'),
  }),
  ContainerSwitch: defineComponent({ name: 'ContainerSwitch', setup: () => () => h('div') }),
}));

const { PillIcon } = await vi.importActual<typeof import('@wow-two-beta/fe-scfd/admin')>('@wow-two-beta/fe-scfd/admin');
const wrappers: ReturnType<typeof mount>[] = [];

afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
  document.body.innerHTML = '';
  world.overviews = [];
  world.groups = [];
});

const source = (sourceId: string, name: string, family: Overview['family'], groupId?: string): Overview => ({
  sourceId,
  name,
  family,
  ...(groupId ? { groupId } : {}),
});

/** Afisha holds one website and one Telegram channel; Teplo two Instagram accounts; Domtut a site and a feed. */
function seedWorld() {
  world.groups = [
    { id: 'afisha', name: 'Afisha Media Group', shortName: 'Afisha' },
    { id: 'teplo', name: 'Teplo Home Bakery', shortName: null },
    { id: 'domtut', name: 'Domtut Real Estate', shortName: '  ' },
  ];
  world.overviews = [
    source('afisha-site', 'Afisha.uz', 'site', 'afisha'),
    source('afisha-tg', 'Afisha on Telegram', 'telegram', 'afisha'),
    source('teplo-main', 'teplo.main', 'instagram', 'teplo'),
    source('teplo-cafe', 'teplo.cafe', 'instagram', 'teplo'),
    source('domtut-site', 'Domtut.uz', 'site', 'domtut'),
    source('domtut-feed', 'Domtut feed', 'feed', 'domtut'),
    source('haven-wiki', 'Haven Wiki', 'site'),
    source('lost-site', 'Lost Site', 'site', 'deleted-group'),
  ];
}

/** A router with the console's page routes, the source routes carrying their `:id`. */
function layoutRouter() {
  const page = { render: () => null };
  return createRouter({
    history: createMemoryHistory(),
    routes: [
      { path: '/', name: 'home', component: page },
      { path: '/sources', name: 'sources', component: page },
      { path: '/sources/:id', name: 'source', component: page },
      { path: '/sources/:id/posts', name: 'source-posts', component: page },
      { path: '/pipelines', name: 'pipelines', component: page },
    ],
  });
}

/** Mounts the console frame at a path, with the sidebar and phone bar stubbed. */
async function frameAt(path: string) {
  const router = layoutRouter();
  await router.push(path);
  await router.isReady();
  const wrapper = mount(AppLayout, {
    attachTo: document.body,
    props: { appVersion: 'test', account: { name: 'Op' } },
    slots: { default: '<p>page</p>' },
    global: {
      plugins: [router],
      stubs: { ConsoleNav: true, PhoneNav: true, RoutePageHeader: true, GalleryViewSwitch: true },
    },
  });
  wrappers.push(wrapper);
  await flushPromises();
  return wrapper;
}

type Frame = Awaited<ReturnType<typeof frameAt>>;

/** The trail's crumbs left to right, as the breadcrumb draws them. */
function crumbsOf(wrapper: Frame) {
  return wrapper.findAll('nav.phone\\:hidden li:not([aria-hidden])').map((item) => {
    const glyph = item.find('.trail-glyph');
    return {
      text: item.text(),
      glyph: glyph.exists(),
      title: glyph.exists() ? glyph.attributes('title') : undefined,
    };
  });
}

/** The glyph path a crumb draws. */
function pathOf(wrapper: Frame, index: number) {
  return wrapper.findAll('nav.phone\\:hidden li:not([aria-hidden])')[index]?.find('svg path').attributes('d');
}

/** The path `PillIcon` draws for a glyph name. */
function glyphPath(name: 'site' | 'telegram' | 'instagram' | 'group') {
  return mount(PillIcon, { props: { name } }).get('path').attributes('d');
}

/** The phone bar's plain title. */
function phoneTitleOf(wrapper: Frame) {
  return wrapper.get('p.not-phone\\:hidden');
}

/** The phone bar's crumbs left to right. */
function phoneCrumbsOf(wrapper: Frame) {
  return wrapper.findAll('nav.not-phone\\:hidden li:not([aria-hidden])').map((item) => item.text());
}

describe('trail crumb rules', () => {
  const afisha = source('afisha-site', 'Afisha.uz', 'site', 'afisha');
  const siblings = [afisha, source('afisha-tg', 'Afisha on Telegram', 'telegram', 'afisha')];
  const group = { id: 'afisha' };

  it('labels the only source of its type in its group by the type, titled with its name', () => {
    expect(showsNameBesideGlyph(afisha, group, siblings)).toBe(false);
    expect(sourceCrumbOf(afisha, group, siblings, '/sources/afisha-site')).toEqual({
      label: 'Website',
      title: 'Afisha.uz',
      glyph: 'site',
      href: '/sources/afisha-site',
    });
    expect(sourceCrumbOf(siblings[1]!, group, siblings)).toEqual({
      label: 'Telegram',
      title: 'Afisha on Telegram',
      glyph: 'telegram',
    });
    const solo = source('teplo-main', 'teplo.main', 'instagram', 'teplo');
    expect(sourceCrumbOf(solo, { id: 'teplo' }, [solo]).label).toBe('Instagram');
  });

  it('keeps the source name as the label when the group holds another source read the same way', () => {
    const twin = source('afisha-feed', 'Afisha feed', 'feed', 'afisha');
    expect(showsNameBesideGlyph(afisha, group, [...siblings, twin])).toBe(true);
    expect(showsNameBesideGlyph(twin, group, [...siblings, twin])).toBe(true);
    expect(sourceCrumbOf(afisha, group, [...siblings, twin])).toEqual({
      label: 'Afisha.uz',
      title: 'Afisha.uz',
      glyph: 'site',
    });
  });

  it('ignores a same-type source that belongs to another group', () => {
    const elsewhere = source('other-site', 'Other.uz', 'site', 'other');
    expect(showsNameBesideGlyph(afisha, group, [...siblings, elsewhere])).toBe(false);
  });

  it('keeps the name for a source with no group or an unknown group', () => {
    const loose = source('loose', 'Loose', 'site');
    expect(showsNameBesideGlyph(loose, undefined, [loose])).toBe(true);
    expect(showsNameBesideGlyph(afisha, undefined, siblings)).toBe(true);
    expect(sourceCrumbOf(loose, undefined, [loose])).toEqual({ label: 'Loose', title: 'Loose', glyph: 'site' });
  });

  it('labels a group by its short name, with the full name as its title, else by its name', () => {
    expect(groupCrumbOf({ name: 'Afisha Media Group', shortName: 'Afisha' }, '/sources#group-afisha')).toEqual({
      label: 'Afisha',
      title: 'Afisha Media Group',
      href: '/sources#group-afisha',
      glyph: 'group',
    });
    expect(groupCrumbOf({ name: 'Teplo Home Bakery', shortName: null }, '/x')).toEqual({
      label: 'Teplo Home Bakery',
      href: '/x',
      glyph: 'group',
    });
  });
});

describe('console trail glyphs', () => {
  it('prints the label beside the glyph, titles the crumb, and keeps a click on the glyph going through the router', async () => {
    const items = [
      { label: 'Sources', href: '/sources' },
      { label: 'Website', title: 'Afisha.uz', href: '/sources/afisha-site', glyph: 'site' as const },
      { label: 'Posts' },
    ];
    const wrapper = mount(ConsoleTrail, {
      props: { crumbs: items, phoneCrumbs: [items[1]!] },
      global: { plugins: [layoutRouter()] },
    });
    wrappers.push(wrapper);
    const link = wrapper.get('a[href="/sources/afisha-site"]');
    expect(link.text()).toBe('Website');
    expect(link.find('.sr-only').exists()).toBe(false);
    expect(link.get('.trail-glyph').attributes('title')).toBe('Afisha.uz');
    expect(link.get('svg').attributes('aria-hidden')).toBe('true');
    await link.get('svg').trigger('click');
    expect(wrapper.emitted('navigate')).toEqual([['/sources/afisha-site']]);
    expect(wrapper.get('a[href="/sources"]').find('svg').exists()).toBe(false);
  });
});

describe('console trail on a tablet or desktop', () => {
  it('starts at the page crumb and drops the section on every page', async () => {
    seedWorld();
    expect(crumbsOf(await frameAt('/'))).toEqual([{ text: 'Home', glyph: false }]);
    expect(crumbsOf(await frameAt('/sources'))).toEqual([{ text: 'Sources', glyph: false }]);
    expect(crumbsOf(await frameAt('/pipelines')).map((crumb) => crumb.text)).toEqual(['Pipelines']);
    const source = crumbsOf(await frameAt('/sources/afisha-site/posts')).map((crumb) => crumb.text);
    expect(source[0]).toBe('Sources');
    expect(source).not.toContain('Collect');
  });

  it('labels a lone type with the type beside its glyph, titled with the source name', async () => {
    seedWorld();
    const wrapper = await frameAt('/sources/afisha-site/posts');
    expect(crumbsOf(wrapper)).toEqual([
      { text: 'Sources', glyph: false },
      { text: 'Afisha', glyph: true, title: 'Afisha Media Group' },
      { text: 'Website', glyph: true, title: 'Afisha.uz' },
      { text: 'Posts', glyph: false },
    ]);
    expect(pathOf(wrapper, 1)).toBe(glyphPath('group'));
    expect(pathOf(wrapper, 2)).toBe(glyphPath('site'));
    expect(wrapper.get('a[href="/sources/afisha-site"]').text()).toBe('Website');
    expect(wrapper.get('a[href="/sources#group-afisha"]').text()).toBe('Afisha');
    expect(wrapper.find('nav.phone\\:hidden .sr-only').exists()).toBe(false);
    const telegram = await frameAt('/sources/afisha-tg/posts');
    expect(crumbsOf(telegram)[2]).toEqual({ text: 'Telegram', glyph: true, title: 'Afisha on Telegram' });
    expect(pathOf(telegram, 2)).toBe(glyphPath('telegram'));
  });

  it('adds the name when the group holds two sources of one type', async () => {
    seedWorld();
    const wrapper = await frameAt('/sources/teplo-cafe/posts');
    expect(crumbsOf(wrapper)).toEqual([
      { text: 'Sources', glyph: false },
      // A long label shortens with an ellipsis, so every glyph crumb keeps its full words as its hover title.
      { text: 'Teplo Home Bakery', glyph: true, title: 'Teplo Home Bakery' },
      { text: 'teplo.cafe', glyph: true, title: 'teplo.cafe' },
      { text: 'Posts', glyph: false },
    ]);
    expect(pathOf(wrapper, 2)).toBe(glyphPath('instagram'));
    expect(crumbsOf(await frameAt('/sources/teplo-main/posts'))[2]).toMatchObject({ text: 'teplo.main' });
  });

  it('counts a website and a feed as one type, since both read as the Website glyph', async () => {
    seedWorld();
    const site = crumbsOf(await frameAt('/sources/domtut-site/posts'));
    expect(site[1]?.text).toBe('Domtut Real Estate');
    expect(site[2]).toEqual({ text: 'Domtut.uz', glyph: true, title: 'Domtut.uz' });
    expect(crumbsOf(await frameAt('/sources/domtut-feed/posts'))[2]).toMatchObject({ text: 'Domtut feed' });
  });

  it('goes from the page straight to a source with no group, glyph and name, with no Other crumb', async () => {
    seedWorld();
    const wrapper = await frameAt('/sources/haven-wiki/posts');
    expect(crumbsOf(wrapper)).toEqual([
      { text: 'Sources', glyph: false },
      { text: 'Haven Wiki', glyph: true, title: 'Haven Wiki' },
      { text: 'Posts', glyph: false },
    ]);
    expect(wrapper.find('a[href="/sources#group-other"]').exists()).toBe(false);
    expect(wrapper.get('a[href="/sources/haven-wiki"]').text()).toBe('Haven Wiki');
    expect(pathOf(wrapper, 1)).toBe(glyphPath('site'));
  });

  it('treats a source whose group id is unknown as ungrouped', async () => {
    seedWorld();
    const wrapper = await frameAt('/sources/lost-site/posts');
    expect(crumbsOf(wrapper)).toEqual([
      { text: 'Sources', glyph: false },
      { text: 'Lost Site', glyph: true, title: 'Lost Site' },
      { text: 'Posts', glyph: false },
    ]);
    expect(wrapper.find('a[href="/sources#group-other"]').exists()).toBe(false);
    expect(wrapper.find('a[href="/sources#group-deleted-group"]').exists()).toBe(false);
    expect(crumbsOf(await frameAt('/sources/lost-site'))).toEqual([
      { text: 'Sources', glyph: false },
      { text: 'Lost Site', glyph: true, title: 'Lost Site' },
    ]);
  });

  it('labels the source crumb with its type as the current page on its overview, titled with the name', async () => {
    seedWorld();
    const wrapper = await frameAt('/sources/afisha-site');
    expect(crumbsOf(wrapper)).toEqual([
      { text: 'Sources', glyph: false },
      { text: 'Afisha', glyph: true, title: 'Afisha Media Group' },
      { text: 'Website', glyph: true, title: 'Afisha.uz' },
    ]);
    expect(wrapper.get('nav.phone\\:hidden [aria-current="page"]').text()).toBe('Website');
  });
});

describe('console trail on a phone', () => {
  it('shows the group and the source with their glyphs on a source page, never the root or a tab', async () => {
    seedWorld();
    for (const [path, trail] of [
      ['/sources/afisha-site/posts', ['Afisha', 'Website']],
      ['/sources/afisha-site', ['Afisha', 'Website']],
      ['/sources/teplo-cafe/posts', ['Teplo Home Bakery', 'teplo.cafe']],
      ['/sources/haven-wiki/posts', ['Haven Wiki']],
    ] as const) {
      const wrapper = await frameAt(path);
      expect(phoneCrumbsOf(wrapper)).toEqual(trail);
      expect(wrapper.get('nav.not-phone\\:hidden [aria-current="page"]').text()).toBe(trail[trail.length - 1]);
      expect(wrapper.find('p.not-phone\\:hidden').exists()).toBe(false);
    }
  });

  it('titles the pages that have no source with the page name', async () => {
    seedWorld();
    expect(phoneTitleOf(await frameAt('/')).text()).toBe('Home');
    expect(phoneTitleOf(await frameAt('/sources')).text()).toBe('Sources');
  });
});
