import { mount } from '@vue/test-utils';
import { describe, expect, it } from 'vitest';
import HarvestPill from '../src/admin/scfdConsole/HarvestPill.vue';
import type { PillTone } from '../src/admin/scfdConsole/SourceWords';

/** The classes of a pill drawn in `tone`. */
const classesOf = (tone: PillTone) => mount(HarvestPill, { props: { tone }, slots: { default: 'x' } }).classes();

describe('harvest pill overlay tones', () => {
  it('draws `glass`, a pill on a card’s photo, in the 45% black wash, a step darker than the photo buttons, with its own blur', () => {
    const glass = classesOf('glass');
    expect(glass).toEqual(
      expect.arrayContaining(['border-white/20', 'bg-black/45', 'text-white', 'backdrop-blur-md', 'min-h-7']),
    );
    expect(glass).not.toContain('bg-black/60');
  });

  it('draws `frost`, a pill on a card’s blurred panel, almost clear with no blur of its own', () => {
    const frost = classesOf('frost');
    expect(frost).toEqual(expect.arrayContaining(['border-white/15', 'bg-white/10', 'text-white', 'min-h-7']));
    expect(frost.some((name) => name.startsWith('backdrop-blur'))).toBe(false);
    expect(frost.some((name) => name.startsWith('bg-black') || name === 'bg-muted')).toBe(false);
  });
});

describe('harvest pill icon', () => {
  it('puts the icon in the badge’s leading slot, on the label’s line and outside the truncating label', () => {
    const pill = mount(HarvestPill, {
      props: { shrinkable: true },
      slots: { icon: '<svg data-icon></svg>', default: 'fashion' },
    });
    expect(pill.find('[data-badge-leading] [data-icon]').exists()).toBe(true);
    expect(pill.find('[data-badge-label] [data-icon]').exists()).toBe(false);
    expect(pill.find('[data-badge-label]').text()).toBe('fashion');
  });

  it('keeps the icon inline before the text of a wrapping pill', () => {
    const pill = mount(HarvestPill, { props: { wrap: true }, slots: { icon: '<svg data-icon></svg>', default: 'x' } });
    expect(pill.find('[data-badge-leading]').exists()).toBe(false);
    expect(pill.find('[data-icon]').exists()).toBe(true);
  });
});
