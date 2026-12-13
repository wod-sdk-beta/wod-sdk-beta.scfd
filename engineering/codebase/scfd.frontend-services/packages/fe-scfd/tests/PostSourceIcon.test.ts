import { mount } from '@vue/test-utils';
import { afterEach, describe, expect, it } from 'vitest';
import PostSourceIcon from '../src/admin/scfdConsole/PostSourceIcon.vue';

const wrappers: ReturnType<typeof mount>[] = [];

function render(props: { decorative?: boolean } = {}) {
  const wrapper = mount(PostSourceIcon, {
    props: { platformInstanceType: 'other', size: 'xs', bare: true, ...props },
    attachTo: document.body,
  });
  wrappers.push(wrapper);
  return wrapper;
}

afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
});

describe('PostSourceIcon', () => {
  it('is a read-only glyph, never a tab stop, so a finger and the tab key skip a 13px target', () => {
    const wrapper = render();
    expect(wrapper.find('[tabindex]').exists()).toBe(false);
    expect(wrapper.get('[data-read-method="site"]').attributes('aria-hidden')).toBeUndefined();
  });

  it('keeps the read method for a screen reader, and hides it when nearby text says the same', () => {
    expect(render().get('.sr-only').text()).toBe('read from its website');
    const decorative = render({ decorative: true });
    expect(decorative.find('.sr-only').exists()).toBe(false);
    expect(decorative.get('[data-read-method]').attributes('aria-hidden')).toBe('true');
  });
});
