import { mount, type VueWrapper } from '@vue/test-utils';
import { afterEach, describe, expect, it } from 'vitest';
import { FocusRing } from '@wow-two-beta/fe/foundation/styles';
import ToggleTileGrid, { type ToggleTileOption } from '../src/admin/scfdConsole/ToggleTileGrid.vue';

const wrappers: VueWrapper[] = [];
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
});

const options: ToggleTileOption[] = [
  { value: 'a', label: 'Alpha' },
  { value: 'b', label: 'A label long enough to wrap onto a second line inside its tile' },
  { value: 'c', label: 'Gamma', isDisabled: true },
];

function mountGrid(props: Partial<InstanceType<typeof ToggleTileGrid>['$props']> = {}) {
  const wrapper = mount(ToggleTileGrid, {
    props: { options, modelValue: ['a'], ...props },
    attrs: { 'aria-label': 'Choices' },
    attachTo: document.body,
  });
  wrappers.push(wrapper);
  return wrapper;
}
const tile = (wrapper: VueWrapper, value: string) => wrapper.get(`[data-tile="${value}"]`);

describe('ToggleTileGrid', () => {
  it('draws one native button per option, its state in aria-pressed, an outlined tile, a selected one highlighted, no check', () => {
    const wrapper = mountGrid();
    const group = wrapper.get('[role="group"]');
    expect(group.attributes('aria-label')).toBe('Choices');
    const tiles = wrapper.findAll('button');
    expect(tiles.map((button) => button.attributes('type'))).toEqual(['button', 'button', 'button']);
    expect(tiles.map((button) => button.attributes('aria-pressed'))).toEqual(['true', 'false', 'false']);
    expect(tiles.map((button) => button.text())).toEqual(options.map((option) => option.label.toLowerCase()));
    expect(tile(wrapper, 'a').classes()).toEqual(
      expect.arrayContaining(['border', 'border-primary', 'ring-1', 'ring-primary', 'bg-primary/12']),
    );
    expect(tile(wrapper, 'b').classes()).toEqual(expect.arrayContaining(['border', 'border-border', 'bg-card']));
    expect(tile(wrapper, 'b').classes()).not.toContain('ring-1');
    // The label sits alone in the cell: no check, ring or other leading indicator.
    for (const value of ['a', 'b']) {
      expect(
        tile(wrapper, value)
          .findAll('span')
          .map((span) => span.attributes()),
      ).toEqual([{ 'data-tile-label': '', class: expect.any(String) }]);
      expect(tile(wrapper, value).find('svg').exists()).toBe(false);
    }
    // The words wrap inside the tile instead of truncating.
    const words = tile(wrapper, 'b').get('[data-tile-label]');
    expect(words.classes()).toEqual(expect.arrayContaining(['min-w-0', 'wrap-break-word']));
    expect(words.classes().some((name) => /^(truncate|whitespace-nowrap|line-clamp)/.test(name))).toBe(false);
  });

  it('displays every label lowercase, as a pill does, and leaves the option and the emitted value as given', async () => {
    const wrapper = mountGrid({
      options: [
        { value: 'Fashion', label: 'Fashion' },
        { value: 'concerts', label: 'Concerts' },
      ],
      modelValue: [],
    });
    expect(wrapper.findAll('[data-tile-label]').map((label) => label.text())).toEqual(['fashion', 'concerts']);
    await tile(wrapper, 'Fashion').trigger('click');
    expect(wrapper.emitted('toggle')).toEqual([['Fashion', true]]);
  });

  it("shows an option's code in its tile as small muted text, with no tooltip, so a touch screen sees it too", () => {
    const wrapper = mountGrid({
      options: [
        { value: 's1', label: 'Thumbnail', code: 's1' },
        { value: 's2', label: 'Card' },
      ],
      modelValue: [],
    });
    const code = tile(wrapper, 's1').get('[data-tile-code]');
    expect(code.text()).toBe('s1');
    expect(code.classes()).toEqual(expect.arrayContaining(['text-xs', 'text-muted-foreground']));
    expect(tile(wrapper, 's1').get('[data-tile-label]').text()).toBe('thumbnail');
    expect(tile(wrapper, 's2').find('[data-tile-code]').exists()).toBe(false);
    expect(document.querySelector('[role="tooltip"]')).toBeNull();
  });

  it('is reached by the keyboard and gives a coarse pointer a 44px hit area', () => {
    const wrapper = mountGrid();
    const alpha = tile(wrapper, 'a');
    expect(alpha.attributes('tabindex')).toBeUndefined();
    (alpha.element as HTMLButtonElement).focus();
    expect(document.activeElement).toBe(alpha.element);
    expect(alpha.classes()).toEqual(
      expect.arrayContaining([
        'relative',
        'min-h-10',
        'pointer-coarse:after:absolute',
        ...FocusRing.Default.split(' '),
      ]),
    );
    expect(alpha.classes().some((name) => name.includes('min-h-[min(44px'))).toBe(true);
  });

  it('emits toggle with the state a tile asks for and keeps no selection of its own', async () => {
    const wrapper = mountGrid();
    await tile(wrapper, 'a').trigger('click');
    await tile(wrapper, 'b').trigger('click');
    expect(wrapper.emitted('toggle')).toEqual([
      ['a', false],
      ['b', true],
    ]);
    expect(tile(wrapper, 'a').attributes('aria-pressed')).toBe('true');
    await wrapper.setProps({ modelValue: ['b'] });
    expect(tile(wrapper, 'a').attributes('aria-pressed')).toBe('false');
    expect(tile(wrapper, 'b').attributes('aria-pressed')).toBe('true');
  });

  it('shows a pending tile busy, with a small spinner at its trailing edge, and takes no taps on it', async () => {
    const wrapper = mountGrid({ modelValue: ['a', 'b'], pendingValues: ['b'] });
    const busy = tile(wrapper, 'b');
    expect(busy.attributes('aria-busy')).toBe('true');
    expect(busy.attributes()).toHaveProperty('data-pending');
    expect(busy.attributes('disabled')).toBeDefined();
    expect(busy.find('[data-tile-spinner]').exists()).toBe(true);
    expect(busy.element.lastElementChild?.hasAttribute('data-tile-spinner')).toBe(true);
    expect(tile(wrapper, 'a').find('[data-tile-spinner]').exists()).toBe(false);
    // A busy tile keeps its full colour; only a stopped one dims.
    expect(busy.classes()).not.toContain('opacity-50');
    expect(tile(wrapper, 'a').attributes('aria-busy')).toBeUndefined();
    busy.element.dispatchEvent(new MouseEvent('click'));
    expect(wrapper.emitted('toggle')).toBeUndefined();
    await wrapper.setProps({ pendingValues: [] });
    expect(tile(wrapper, 'b').attributes('disabled')).toBeUndefined();
    expect(tile(wrapper, 'b').find('[data-tile-spinner]').exists()).toBe(false);
    expect(tile(wrapper, 'b').attributes('aria-busy')).toBeUndefined();
  });

  it('stops one tile by its option and every tile by isDisabled', async () => {
    const wrapper = mountGrid();
    const gamma = tile(wrapper, 'c');
    expect(gamma.attributes('disabled')).toBeDefined();
    expect(gamma.classes()).toContain('opacity-50');
    expect(tile(wrapper, 'a').attributes('disabled')).toBeUndefined();
    gamma.element.dispatchEvent(new MouseEvent('click'));
    expect(wrapper.emitted('toggle')).toBeUndefined();

    await wrapper.setProps({ isDisabled: true });
    for (const button of wrapper.findAll('button')) {
      expect(button.attributes('disabled')).toBeDefined();
      button.element.dispatchEvent(new MouseEvent('click'));
    }
    expect(wrapper.emitted('toggle')).toBeUndefined();
  });

  it('lays the tiles in two columns by default, one on request, and never more than two', async () => {
    const wrapper = mountGrid();
    const group = () => wrapper.get('[role="group"]');
    expect(group().attributes('data-columns')).toBe('2');
    expect(group().classes()).toContain('grid-cols-2');
    await wrapper.setProps({ columns: 1 });
    expect(group().attributes('data-columns')).toBe('1');
    expect(group().classes()).toContain('grid-cols-1');
    await wrapper.setProps({ columns: 4 as unknown as 2 });
    expect(group().attributes('data-columns')).toBe('2');
    expect(group().classes()).toContain('grid-cols-2');
    expect(
      group()
        .classes()
        .some((name) => /grid-cols-([3-9]|1\d)/.test(name)),
    ).toBe(false);
  });
});
