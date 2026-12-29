import { mount } from '@vue/test-utils';
import { afterEach, describe, expect, it } from 'vitest';
import { defineComponent, h, nextTick, ref } from 'vue';
import {
  scrollEdgeMask,
  scrollEdgesOf,
  useScrollEdges,
} from '../src/to-extract/presentation/layout/scrollArea/UseScrollEdges';

const wrappers: ReturnType<typeof mount>[] = [];
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
});

/** A scroller whose metrics are stubbed: 200px of viewport over 600px of content, scrolled to a chosen point. */
function scroller(content = 600, viewport = 200) {
  const el = document.createElement('div');
  let position = 0;
  Object.defineProperties(el, {
    scrollWidth: { value: content, configurable: true },
    clientWidth: { value: viewport, configurable: true },
    scrollLeft: {
      get: () => position,
      set: (value: number) => {
        position = value;
      },
      configurable: true,
    },
  });
  return {
    el,
    scrollTo(value: number) {
      position = value;
      el.dispatchEvent(new Event('scroll'));
    },
  };
}

function track(el: HTMLElement) {
  let edges!: ReturnType<typeof useScrollEdges>;
  const target = ref<HTMLElement | null>(el);
  const wrapper = mount(
    defineComponent({
      setup() {
        edges = useScrollEdges(target);
        return () => h('div');
      },
    }),
  );
  wrappers.push(wrapper);
  return { edges, target, wrapper };
}

describe('scroll edges', () => {
  it('reports only the right edge at the start, both mid-way and only the left edge at the end', () => {
    const strip = scroller();
    const { edges } = track(strip.el);
    expect([edges.left.value, edges.right.value]).toEqual([false, true]);

    strip.scrollTo(200);
    expect([edges.left.value, edges.right.value]).toEqual([true, true]);

    strip.scrollTo(400);
    expect([edges.left.value, edges.right.value]).toEqual([true, false]);

    strip.scrollTo(0);
    expect([edges.left.value, edges.right.value]).toEqual([false, true]);
  });

  it('treats a fractional position within a pixel of an end as being at it', () => {
    expect(scrollEdgesOf({ scrollLeft: 0.4, clientWidth: 200, scrollWidth: 600 })).toEqual({
      left: false,
      right: true,
    });
    expect(scrollEdgesOf({ scrollLeft: 399.6, clientWidth: 200, scrollWidth: 600 })).toEqual({
      left: true,
      right: false,
    });
  });

  it('reports neither edge when everything fits', () => {
    const strip = scroller(200, 200);
    const { edges } = track(strip.el);
    expect([edges.left.value, edges.right.value]).toEqual([false, false]);
  });

  it('re-reads on a window resize and when asked to update', () => {
    const strip = scroller(200, 200);
    const { edges } = track(strip.el);
    Object.defineProperty(strip.el, 'scrollWidth', { value: 600, configurable: true });
    window.dispatchEvent(new Event('resize'));
    expect(edges.right.value).toBe(true);

    Object.defineProperty(strip.el, 'scrollWidth', { value: 200, configurable: true });
    edges.update();
    expect(edges.right.value).toBe(false);
  });

  it('reports no edge without an element and follows the element once it is set', async () => {
    const strip = scroller();
    const { edges, target } = track(strip.el);
    target.value = null;
    await nextTick();
    expect([edges.left.value, edges.right.value]).toEqual([false, false]);

    target.value = strip.el;
    await nextTick();
    expect(edges.right.value).toBe(true);
  });

  it('stops listening to the element when its owner unmounts', () => {
    const strip = scroller();
    const { edges, wrapper } = track(strip.el);
    wrapper.unmount();
    wrappers.splice(wrappers.indexOf(wrapper), 1);
    strip.scrollTo(400);
    expect([edges.left.value, edges.right.value]).toEqual([false, true]);
  });
});

describe('scroll edge mask', () => {
  it('draws nothing when neither edge has more', () => {
    expect(scrollEdgeMask({ left: false, right: false })).toBeUndefined();
  });

  it('fades the left edge only, the right edge only, or both', () => {
    expect(scrollEdgeMask({ left: true, right: false }, '2rem')).toBe(
      'linear-gradient(to right, transparent, #000 2rem)',
    );
    expect(scrollEdgeMask({ left: false, right: true }, '2rem')).toBe(
      'linear-gradient(to right, #000 calc(100% - 2rem), transparent)',
    );
    expect(scrollEdgeMask({ left: true, right: true }, '2rem')).toBe(
      'linear-gradient(to right, transparent, #000 2rem, #000 calc(100% - 2rem), transparent)',
    );
  });
});
