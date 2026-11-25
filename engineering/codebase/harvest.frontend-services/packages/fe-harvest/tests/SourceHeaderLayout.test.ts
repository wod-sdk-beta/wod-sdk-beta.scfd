import { mount } from '@vue/test-utils';
import { Tooltip } from '@wow-two-beta/fe/presentation/overlays';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { ref } from 'vue';
import SourceHeader from '../src/admin/harvestConsole/SourceHeader.vue';
import { HarvestConsoleKey } from '../src/admin/harvestConsole/HarvestConsole';
import type { SourceOverviewModel } from '../src/contracts';

const wrappers: ReturnType<typeof mount>[] = [];
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
});

const narrow = '@max-[34rem]/source:';

/** Afisha.uz, read as a site, in the group the console files it under. */
const source = {
  sourceId: 'source-1',
  name: 'Afisha.uz',
  family: 'site',
  handle: 'www.afisha.uz',
  groupId: 'group-1',
  state: 'healthy',
  sourceState: 'active',
  sections: [],
} as unknown as SourceOverviewModel;

function mountHeader({
  group = { id: 'group-1', name: 'Afisha Uzbekistan' } as { id: string; name: string; shortName?: string | null },
  operator = true,
  family = 'site',
} = {}) {
  const session = {
    pending: ref(false),
    canOperate: ref(operator),
    canWrite: () => true,
    groupOf: () => group,
    pipelines: ref([]),
    capabilities: ref({}),
    client: ref(undefined),
    sourceOf: () => undefined,
    navigation: ref({ href: () => '/sources?group=group-1', go: vi.fn() }),
    setSourcePaused: vi.fn(),
    harvestNow: vi.fn(),
  };
  const wrapper = mount(SourceHeader, {
    props: { source: { ...source, family } as SourceOverviewModel },
    global: { provide: { [HarvestConsoleKey as symbol]: session } },
  });
  wrappers.push(wrapper);
  return wrapper;
}

describe('source header on a narrow screen', () => {
  it('shows the group pill on the phone class only, with the group label as its text and tooltip', () => {
    const wrapper = mountHeader({ group: { id: 'group-1', name: 'Afisha Uzbekistan', shortName: ' Afisha ' } });
    const pill = wrapper.find('[data-source-metadata] a');
    expect(pill.classes()).toContain('not-phone:hidden');
    expect(pill.classes()).toContain('min-w-0');
    expect(pill.text()).toBe('Afisha');
    expect(pill.find('.truncate').exists()).toBe(true);
    const tooltips = wrapper.findAllComponents(Tooltip).map((tooltip) => tooltip.props('content'));
    expect(tooltips).toContain('All sources of Afisha');
  });

  it('falls back to the group name without a short name', () => {
    const wrapper = mountHeader();
    expect(wrapper.find('[data-source-metadata] a').text()).toBe('Afisha Uzbekistan');
  });

  it('keeps the type pill and the group pill on one row that never wraps', () => {
    const wrapper = mountHeader();
    const row = wrapper.find('[data-source-metadata] > div');
    expect(row.classes()).not.toContain('flex-wrap');
    expect(row.classes()).toContain('min-w-0');
    expect(row.element.children).toHaveLength(2);
  });

  it('steps the source icon down on a narrow header', () => {
    const wrapper = mountHeader();
    const title = wrapper.find('header > div > div');
    expect(title.classes()).toContain(`${narrow}[&_[data-read-method]]:size-10`);
    expect(wrapper.find('[data-read-method]').classes()).toContain('size-14');
  });
});

describe('source header actions', () => {
  it('renders the open link, the switch and the harvest button with their names, in the wide order', () => {
    const wrapper = mountHeader();
    const actions = wrapper.find('[role="group"][aria-label="Source actions"]');
    const link = actions.find('a[target="_blank"]');
    expect(link.attributes()).toMatchObject({
      'aria-label': 'Open the site',
      href: 'https://www.afisha.uz/',
      rel: 'noopener noreferrer',
    });
    expect(link.text()).toBe('Open the site');

    const switcher = actions.find('[role="group"][aria-label="Read Afisha.uz"]');
    expect(switcher.findAll('button').map((button) => button.text())).toEqual(['Enabled', 'Disabled']);
    expect(actions.findAll('button').some((button) => button.text() === 'Harvest now')).toBe(true);

    const order = Array.from(actions.element.children).map((child) =>
      child.matches('a') ? 'open' : child.querySelector('[role="group"]') ? 'switch' : 'harvest',
    );
    expect(order).toEqual(['open', 'switch', 'harvest']);
  });

  it('lays the narrow header out as the switch across a row, then Harvest now beside an icon-only link', () => {
    const wrapper = mountHeader();
    const actions = wrapper.find('[aria-label="Source actions"]');
    expect(actions.classes()).toContain('flex-wrap');

    const link = actions.find('a[target="_blank"]');
    expect(link.classes()).toEqual(
      expect.arrayContaining([`${narrow}order-3`, `${narrow}aspect-square`, `${narrow}px-0!`]),
    );
    expect(link.find('span').classes()).toContain(`${narrow}sr-only`);
    expect(link.find('svg').attributes('aria-hidden')).toBe('true');

    const switchHolder = actions.find('[role="group"][aria-label="Read Afisha.uz"]').element.parentElement!;
    expect(Array.from(switchHolder.classList)).toEqual(expect.arrayContaining([`${narrow}order-1`, `${narrow}w-full`]));
    const halves = actions.find('[role="group"][aria-label="Read Afisha.uz"]').findAll('button');
    for (const half of halves) expect(half.classes()).toContain(`${narrow}flex-1`);

    const harvest = actions.findAll('button').find((button) => button.text() === 'Harvest now')!;
    expect(harvest.classes()).toContain(`${narrow}w-full`);
    expect(Array.from(harvest.element.parentElement!.classList)).toEqual(
      expect.arrayContaining([`${narrow}order-2`, `${narrow}flex-1`]),
    );
  });

  it('keeps the words on the link when no harvest button sits beside it', () => {
    const wrapper = mountHeader({ family: 'instagram' });
    const link = wrapper.find('a[target="_blank"]');
    expect(link.attributes('aria-label')).toBe('Open source');
    expect(link.find('span').classes()).not.toContain(`${narrow}sr-only`);
    expect(link.classes()).not.toContain(`${narrow}aspect-square`);
  });

  it('shows only the link, with its words, to a viewer who cannot operate', () => {
    const wrapper = mountHeader({ operator: false });
    const actions = wrapper.find('[aria-label="Source actions"]');
    expect(actions.findAll('button')).toHaveLength(0);
    expect(actions.find('a').text()).toBe('Open the site');
  });
});
