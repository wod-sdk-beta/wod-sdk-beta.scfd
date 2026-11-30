import { mount } from '@vue/test-utils';
import { afterEach, describe, expect, it } from 'vitest';
import NewPostsBars from '../src/admin/harvestConsole/NewPostsBars.vue';

const wrappers: ReturnType<typeof mount>[] = [];
const Days = [0, 1, 0, 2, 0, 0, 3, 1, 0, 0, 1, 0, 2, 4];
const StripWidth = 140;

function render(props: Record<string, unknown> = {}) {
  const wrapper = mount(NewPostsBars, { props: { values: Days, fill: true, ...props }, attachTo: document.body });
  wrappers.push(wrapper);
  return wrapper;
}

/** happy-dom has no layout: the strip is 140px wide from the left edge of the page. */
function layOut(strip: HTMLElement) {
  strip.getBoundingClientRect = () =>
    ({ left: 0, right: StripWidth, width: StripWidth, top: 0, bottom: 28, height: 28 }) as DOMRect;
}

/** A pointer event at `x` along the strip. */
function pointer(type: string, x: number) {
  return new PointerEvent(type, { clientX: x, bubbles: true });
}

afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
});

describe('NewPostsBars', () => {
  it('is one tab stop for all the days, not a button per day', () => {
    const wrapper = render();
    expect(wrapper.findAll('button')).toHaveLength(0);
    expect(wrapper.findAll('[tabindex]')).toHaveLength(1);
    expect(wrapper.findAll('[data-day]')).toHaveLength(14);
    const strip = wrapper.get('[role="slider"]');
    expect(strip.attributes('tabindex')).toBe('0');
    expect(strip.attributes('aria-label')).toBe('New posts over 14 days, 14 in all');
    expect(strip.attributes('aria-valuemin')).toBe('1');
    expect(strip.attributes('aria-valuemax')).toBe('14');
    expect(strip.attributes('aria-valuenow')).toBe('14');
    expect(strip.attributes('aria-valuetext')).toMatch(/· 4 new posts$/);
  });

  it('keeps its drawn height and reaches 44px under a coarse pointer through a pseudo-element hit area', () => {
    const strip = render().get('[role="slider"]');
    expect(strip.classes()).not.toContain('pointer-coarse:min-h-11');
    expect(strip.classes()).toEqual(
      expect.arrayContaining([
        'relative',
        'touch-pan-y',
        'pointer-coarse:after:absolute',
        'pointer-coarse:after:inset-x-0',
        "pointer-coarse:after:content-['']",
        'pointer-coarse:after:-inset-y-2',
      ]),
    );
  });

  it('sizes the hit area from a height other than 28px', () => {
    const strip = render({ height: 20 }).get('[role="slider"]');
    expect(strip.classes()).not.toContain('pointer-coarse:min-h-11');
    expect(strip.classes()).toContain('pointer-coarse:after:inset-y-(--posts-hit)');
    expect((strip.element as HTMLElement).style.getPropertyValue('--posts-hit')).toBe('-12px');
  });

  it('reads the day under the pointer, and keeps the one a tap picked', async () => {
    const wrapper = render({ showReadout: true });
    const strip = wrapper.get('[role="slider"]');
    layOut(strip.element as HTMLElement);
    const readout = () => wrapper.get('[aria-hidden="true"]').text();
    expect(readout()).toBe('14 new posts');

    // 140px over 14 days is 10px a day: x = 65 is the seventh day, three new posts
    strip.element.dispatchEvent(pointer('pointermove', 65));
    await wrapper.vm.$nextTick();
    expect(readout()).toMatch(/· 3 new posts$/);

    strip.element.dispatchEvent(pointer('pointerleave', 65));
    await wrapper.vm.$nextTick();
    expect(readout()).toBe('14 new posts');

    strip.element.dispatchEvent(pointer('pointerdown', 135));
    strip.element.dispatchEvent(pointer('pointerleave', 135));
    await wrapper.vm.$nextTick();
    expect(readout()).toMatch(/· 4 new posts$/);
    expect(strip.attributes('aria-valuenow')).toBe('14');

    await strip.trigger('blur');
    expect(readout()).toBe('14 new posts');
  });

  it('moves along the days with the arrow keys and clears on Escape', async () => {
    const wrapper = render({ showReadout: true });
    const strip = wrapper.get('[role="slider"]');
    await strip.trigger('focus');
    expect(strip.attributes('aria-valuenow')).toBe('14');
    await strip.trigger('keydown', { key: 'ArrowLeft' });
    expect(strip.attributes('aria-valuenow')).toBe('13');
    await strip.trigger('keydown', { key: 'Home' });
    expect(strip.attributes('aria-valuenow')).toBe('1');
    await strip.trigger('keydown', { key: 'ArrowLeft' });
    expect(strip.attributes('aria-valuenow')).toBe('1');
    await strip.trigger('keydown', { key: 'End' });
    await strip.trigger('keydown', { key: 'ArrowRight' });
    expect(strip.attributes('aria-valuenow')).toBe('14');
    await strip.trigger('keydown', { key: 'ArrowLeft' });
    await strip.trigger('keydown', { key: 'Escape' });
    expect(wrapper.get('[aria-hidden="true"]').text()).toBe('14 new posts');
  });
});
