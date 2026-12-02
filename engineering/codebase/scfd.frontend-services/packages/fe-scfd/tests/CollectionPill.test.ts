import { mount } from '@vue/test-utils';
import { describe, expect, it } from 'vitest';
import { SurfaceStyle } from '@wow-two-beta/fe/foundation/styles';
import CollectionPill from '../src/admin/scfdConsole/CollectionPill.vue';
import { PillTone } from '../src/admin/scfdConsole/SourceWords';

/** The classes of a pill drawn in `tone`. */
const classesOf = (tone: PillTone) => mount(CollectionPill, { props: { tone }, slots: { default: 'x' } }).classes();

describe('collection pill overlay tones', () => {
  it('draws `tint` as the SDK’s tint pill at its 24px `md` size, with no SCFD tint, border, blur or height', () => {
    const tint = classesOf(PillTone.Tint);
    expect(tint).toEqual(expect.arrayContaining([SurfaceStyle.Tint, 'h-6']));
    expect(tint.some((name) => name.startsWith('backdrop-blur'))).toBe(false);
    for (const name of ['bg-black/45', 'border-white/20', 'min-h-7', 'h-auto', 'px-3'])
      expect(tint).not.toContain(name);
  });

  it('draws `frost` as the SDK’s frost pill at its 24px `md` size, with no blur of its own', () => {
    const frost = classesOf(PillTone.Frost);
    expect(frost).toEqual(expect.arrayContaining([SurfaceStyle.Frost, 'h-6']));
    expect(frost.some((name) => name.startsWith('backdrop-blur'))).toBe(false);
    for (const name of ['bg-white/10', 'border-white/15', 'min-h-7', 'h-auto', 'bg-muted'])
      expect(frost).not.toContain(name);
  });

  it('keeps `glassSuccess` in the SDK’s success colours at the same size', () => {
    const glassSuccess = classesOf(PillTone.GlassSuccess);
    expect(glassSuccess).toEqual(expect.arrayContaining(['bg-success-900/60', 'text-success-50', 'h-6']));
    expect(glassSuccess).not.toContain('min-h-7');
  });

  it('lets a wrapping over-media pill grow past one line', () => {
    const pill = mount(CollectionPill, { props: { tone: PillTone.Frost, wrap: true }, slots: { default: 'x' } });
    expect(pill.classes()).toEqual(
      expect.arrayContaining(['h-auto', 'py-0.5', 'whitespace-normal', SurfaceStyle.Frost]),
    );
  });
});

describe('collection pill icon', () => {
  it('puts the icon in the badge’s leading slot, on the label’s line and outside the truncating label', () => {
    const pill = mount(CollectionPill, {
      props: { shrinkable: true },
      slots: { icon: '<svg data-icon></svg>', default: 'fashion' },
    });
    expect(pill.find('[data-pill-leading] [data-icon]').exists()).toBe(true);
    expect(pill.find('[data-pill-label] [data-icon]').exists()).toBe(false);
    expect(pill.find('[data-pill-label]').text()).toBe('fashion');
  });

  it('keeps the icon inline before the text of a wrapping pill', () => {
    const pill = mount(CollectionPill, {
      props: { wrap: true },
      slots: { icon: '<svg data-icon></svg>', default: 'x' },
    });
    expect(pill.find('[data-pill-leading]').exists()).toBe(false);
    expect(pill.find('[data-icon]').exists()).toBe(true);
  });
});
