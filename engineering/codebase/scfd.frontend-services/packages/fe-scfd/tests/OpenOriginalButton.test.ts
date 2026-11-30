import { mount } from '@vue/test-utils';
import { Tooltip } from '@wow-two-beta/fe/presentation/overlays';
import { afterEach, describe, expect, it } from 'vitest';
import OpenOriginalButton from '../src/admin/scfdConsole/OpenOriginalButton.vue';

const wrappers: ReturnType<typeof mount>[] = [];
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
});

function mountButton(props: InstanceType<typeof OpenOriginalButton>['$props'], attrs: Record<string, unknown> = {}) {
  const wrapper = mount(OpenOriginalButton, { props, attrs, attachTo: document.body });
  wrappers.push(wrapper);
  return wrapper;
}

describe('open the original button', () => {
  it('links the original in a new tab with a lucide arrow, its name and the caller’s placement', () => {
    const wrapper = mountButton(
      { href: 'https://www.afisha.uz/ru/fashion/1', label: 'Open the original of Runway' },
      { class: 'absolute top-3 right-3 z-20' },
    );
    const link = wrapper.get('a');
    expect(link.attributes()).toMatchObject({
      href: 'https://www.afisha.uz/ru/fashion/1',
      target: '_blank',
      rel: 'noopener noreferrer',
      'aria-label': 'Open the original of Runway',
      'data-open-original': 'link',
    });
    expect(link.classes()).toEqual(
      expect.arrayContaining(['absolute', 'top-3', 'right-3', 'z-20', 'size-8', 'rounded-full', 'bg-black/35']),
    );
    const icon = link.get('svg');
    expect(icon.classes()).toContain('lucide-arrow-up-right-icon');
    expect(icon.attributes('aria-hidden')).toBe('true');
    expect(wrapper.getComponent(Tooltip).props('content')).toBe('Open the original');
  });

  it('adds the doubt to its tooltip when the last check could not confirm the post', () => {
    const wrapper = mountButton({ href: 'https://t.me/afisha/1', label: 'Open the original post', suspect: true });
    expect(wrapper.getComponent(Tooltip).props('content')).toBe(
      'Open the original — the last check could not confirm it is still there',
    );
  });

  it('says why there is no link, as a focusable dashed mark in its place', () => {
    const wrapper = mountButton({ label: 'Open the original of Runway', unavailable: 'Removed from the source' });
    expect(wrapper.find('a').exists()).toBe(false);
    const mark = wrapper.get('[role="img"]');
    expect(mark.attributes()).toMatchObject({
      'aria-label': 'Removed from the source',
      tabindex: '0',
      'data-open-original': 'unavailable',
    });
    expect(mark.classes()).toContain('border-dashed');
    expect(mark.get('svg').classes()).toContain('lucide-unlink-icon');
    expect(wrapper.getComponent(Tooltip).props('content')).toBe('Removed from the source');
  });

  it('draws nothing without a link or a reason', () => {
    const wrapper = mountButton({ label: 'Open the original post' });
    expect(wrapper.find('a').exists()).toBe(false);
    expect(wrapper.find('[role="img"]').exists()).toBe(false);
  });
});
