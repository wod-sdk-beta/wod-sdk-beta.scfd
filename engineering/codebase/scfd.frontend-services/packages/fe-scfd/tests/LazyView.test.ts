import { flushPromises, mount, type VueWrapper } from '@vue/test-utils';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { defineComponent, h, type Component, type FunctionalComponent } from 'vue';
import { lazyView, useViewLoaders, type ViewLoader } from '../src/admin/scfdConsole/LazyView';

const wrappers: VueWrapper[] = [];
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
  vi.unstubAllGlobals();
});

const Posts: FunctionalComponent<{ name?: string }> = ({ name }) => h('p', `Posts of ${name}`);

/** A view as `import()` gives it. */
const moduleOf = <TView>(view: TView) => ({ default: view, [Symbol.toStringTag]: 'Module' });

/** A chunk that lands, or fails, when the test says so. */
function chunkOf<TView>(view: TView) {
  let land!: () => void;
  let fail!: () => void;
  const module = new Promise<{ default: TView }>((resolve, reject) => {
    land = () => resolve(moduleOf(view));
    fail = () => reject(new Error('Gone'));
  });
  return { load: vi.fn(() => module), land, fail };
}

function show(view: Component, props = {}) {
  const wrapper = mount(defineComponent(() => () => h('main', h(view, props))));
  wrappers.push(wrapper);
  return wrapper;
}

describe('a view whose code loads when it is shown', () => {
  it('holds a place as tall as the screen until its code is here, then shows with its props', async () => {
    const chunk = chunkOf(Posts);
    const wrapper = show(lazyView(chunk.load), { name: 'Afisha' });
    const place = wrapper.get('[role="status"]');
    expect(place.text()).toBe('Loading…');
    expect(place.classes()).toContain('min-h-dvh');
    chunk.land();
    await flushPromises();
    expect(wrapper.text()).toBe('Posts of Afisha');
  });

  it('says that its code did not load, and Retry reloads the page', async () => {
    vi.spyOn(console, 'error').mockReturnValue();
    vi.spyOn(console, 'warn').mockReturnValue();
    const reload = vi.spyOn(window.location, 'reload').mockReturnValue();
    const chunk = chunkOf(Posts);
    const wrapper = show(lazyView(chunk.load), { name: 'Afisha' });
    chunk.fail();
    await flushPromises();
    expect(wrapper.get('[role="alert"]').text()).toBe('This part of the page could not be loaded.');
    await wrapper.get('button').trigger('click');
    expect(reload).toHaveBeenCalledOnce();
  });

  it('asks for its code again when it is opened after a failure', async () => {
    vi.spyOn(console, 'error').mockReturnValue();
    vi.spyOn(console, 'warn').mockReturnValue();
    const load = vi.fn<ViewLoader<typeof Posts>>().mockRejectedValueOnce(new Error('Gone'));
    load.mockResolvedValue(moduleOf(Posts));
    const View = lazyView(load);
    show(View, { name: 'Afisha' });
    await flushPromises();
    const again = show(View, { name: 'Afisha' });
    await flushPromises();
    expect(again.text()).toBe('Posts of Afisha');
  });
});

describe('the code of the views a page offers', () => {
  /** A page over the open view's chunk and one other, with the browser's idle moment in the test's hands. */
  function open(idle?: (work: () => void) => number) {
    vi.stubGlobal('requestIdleCallback', idle);
    if (!idle) Reflect.deleteProperty(globalThis, 'requestIdleCallback');
    vi.stubGlobal('cancelIdleCallback', vi.fn());
    const opened = chunkOf(Posts);
    const other = vi.fn<ViewLoader>().mockRejectedValue(new Error('Gone'));
    const wrapper = show({
      setup() {
        useViewLoaders(opened.load, () => [opened.load, other]);
        return () => null;
      },
    });
    return { opened, other, wrapper };
  }

  it('loads the open view’s at once and the others’ when the browser is idle', async () => {
    let work: (() => void) | undefined;
    const { opened, other } = open((next) => ((work = next), 1));
    expect(opened.load).toHaveBeenCalledOnce();
    await flushPromises();
    expect(work).toBeUndefined();
    opened.land();
    await flushPromises();
    expect(other).not.toHaveBeenCalled();
    work!();
    expect(other).toHaveBeenCalledOnce();
  });

  it('waits a moment in a browser that does not say when it is idle', async () => {
    vi.useFakeTimers();
    try {
      const { opened, other } = open();
      opened.land();
      await vi.advanceTimersByTimeAsync(1000);
      expect(other).not.toHaveBeenCalled();
      await vi.advanceTimersByTimeAsync(1000);
      expect(other).toHaveBeenCalledOnce();
    } finally {
      vi.useRealTimers();
    }
  });

  it('loads nothing more once the page is left', async () => {
    const idle = vi.fn(() => 1);
    const { opened, wrapper } = open(idle);
    wrapper.unmount();
    opened.land();
    await flushPromises();
    expect(idle).not.toHaveBeenCalled();
  });
});
