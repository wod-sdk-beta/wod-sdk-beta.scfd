import { shallowRef } from 'vue';
import { mount } from '@vue/test-utils';
import { afterEach, describe, expect, it, vi } from 'vitest';
import type { ConsoleNavigation, ScfdConsole } from '../src/admin/scfdConsole/ScfdConsole';
import BackLink from '../src/admin/scfdConsole/BackLink.vue';

let session: ScfdConsole;
vi.mock('../src/admin/scfdConsole/ScfdConsole', () => ({ useScfdConsole: () => session }));
const wrappers: ReturnType<typeof mount>[] = [];
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
});

function show(navigation?: ConsoleNavigation) {
  session = { navigation: shallowRef(navigation) } as unknown as ScfdConsole;
  const wrapper = mount(BackLink, { props: { to: { kind: 'entities' }, label: 'All entities' } });
  wrappers.push(wrapper);
  return wrapper;
}

describe('back link', () => {
  it('links to the place it names, with a decorative chevron and the label as its name', () => {
    const wrapper = show({ href: (place) => `/#/${place.kind}`, go: vi.fn() });
    const link = wrapper.get('a');
    expect(link.attributes('href')).toBe('/#/entities');
    expect(link.text()).toBe('All entities');
    expect(link.get('svg').attributes('aria-hidden')).toBe('true');
  });

  it('keeps a visible focus ring for the keyboard', () => {
    const link = show({ href: () => '/x', go: vi.fn() }).get('a');
    expect(link.classes()).toEqual(
      expect.arrayContaining([
        'focus-visible:outline-2',
        'focus-visible:outline-offset-2',
        'focus-visible:outline-ring',
      ]),
    );
    expect(link.classes()).not.toContain('outline-none');
  });

  it('opens the place in the app on a plain click, and leaves a modified click to the browser', async () => {
    const go = vi.fn();
    const link = show({ href: () => '/x', go }).get('a');
    await link.trigger('click', { ctrlKey: true });
    expect(go).not.toHaveBeenCalled();
    await link.trigger('click');
    expect(go).toHaveBeenCalledWith({ kind: 'entities' });
  });

  it('shows its label alone when the host app gives no navigation', () => {
    const wrapper = show();
    expect(wrapper.find('a').exists()).toBe(false);
    expect(wrapper.text()).toBe('All entities');
  });
});
