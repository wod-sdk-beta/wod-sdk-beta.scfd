import { mount } from '@vue/test-utils';
import { describe, expect, it } from 'vitest';
import HarvestPill from '../src/admin/harvestConsole/HarvestPill.vue';
import type { PillTone } from '../src/admin/harvestConsole/SourceWords';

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
