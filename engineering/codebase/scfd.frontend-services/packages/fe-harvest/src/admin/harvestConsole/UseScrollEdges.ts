import { ref, watch, type Ref } from 'vue';

/** Whether a horizontally scrolling element has more content past its left edge or its right edge. */
export interface ScrollEdges {
  readonly left: boolean;
  readonly right: boolean;
}

/** The pixels of slack at either end that still count as "at the end", so a fractional scroll leaves no ghost fade. */
const EdgeSlack = 1;

/** The width of the fade a cue draws over an edge. */
export const EdgeFadeSize = '1.75rem';

/** Reads which edges of a scroller have more to scroll to, from its current metrics. */
export function scrollEdgesOf(el: Pick<HTMLElement, 'scrollLeft' | 'scrollWidth' | 'clientWidth'>): ScrollEdges {
  return {
    left: el.scrollLeft > EdgeSlack,
    right: el.scrollLeft + el.clientWidth < el.scrollWidth - EdgeSlack,
  };
}

/** A mask that fades only the edges that have more to scroll to; `undefined` when neither does. */
export function scrollEdgeMask(edges: ScrollEdges, size: string = EdgeFadeSize): string | undefined {
  const stops = [
    ...(edges.left ? ['transparent', `#000 ${size}`] : []),
    ...(edges.right ? [`#000 calc(100% - ${size})`, 'transparent'] : []),
  ];
  return stops.length ? `linear-gradient(to right, ${stops.join(', ')})` : undefined;
}

/**
 * Tracks whether a horizontally scrolling element has more to scroll to on its left and right, for edge cues. It
 * re-reads on scroll, when the element or one of its children changes size, when children come or go, and on window
 * resize. The edges are physical (left and right), for a left-to-right strip.
 */
export function useScrollEdges(target: Ref<HTMLElement | null | undefined>) {
  const left = ref(false);
  const right = ref(false);

  function update() {
    const edges = target.value ? scrollEdgesOf(target.value) : { left: false, right: false };
    left.value = edges.left;
    right.value = edges.right;
  }

  watch(
    target,
    (el, _previous, onCleanup) => {
      update();
      if (!el) return;
      const resize = typeof ResizeObserver === 'undefined' ? undefined : new ResizeObserver(() => update());
      const watchChildren = () => {
        resize?.observe(el);
        for (const child of Array.from(el.children)) resize?.observe(child);
      };
      const mutations =
        typeof MutationObserver === 'undefined'
          ? undefined
          : new MutationObserver(() => {
              watchChildren();
              update();
            });
      el.addEventListener('scroll', update, { passive: true });
      window.addEventListener('resize', update);
      watchChildren();
      mutations?.observe(el, { childList: true });
      onCleanup(() => {
        el.removeEventListener('scroll', update);
        window.removeEventListener('resize', update);
        resize?.disconnect();
        mutations?.disconnect();
      });
    },
    { immediate: true, flush: 'post' },
  );

  return { left, right, update };
}
