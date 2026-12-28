import { mount } from '@vue/test-utils';
import { afterEach, describe, expect, it } from 'vitest';
import ContentSourceIcon from '../src/admin/scfdConsole/ContentSourceIcon.vue';
import { spokenText } from './SpokenText';

const wrappers: ReturnType<typeof mount>[] = [];

function render(props: { decorative?: boolean } = {}) {
  const wrapper = mount(ContentSourceIcon, {
    props: { platformInstanceType: 'other', size: 'xs', bare: true, ...props },
    attachTo: document.body,
  });
  wrappers.push(wrapper);
  return wrapper;
}

afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
});

describe('ContentSourceIcon', () => {
  it('is a read-only glyph, never a tab stop, so a finger and the tab key skip a 13px target', () => {
    const wrapper = render();
    expect(wrapper.find('[tabindex]').exists()).toBe(false);
    expect(wrapper.get('[data-read-method="site"]').attributes('aria-hidden')).toBeUndefined();
  });

  it('keeps the read method for a screen reader, and hides it when nearby text says the same', () => {
    expect(spokenText(render().element)).toBe('read from its website');
    const decorative = render({ decorative: true });
    expect(decorative.text()).toBe('');
    expect(decorative.get('[data-read-method]').attributes('aria-hidden')).toBe('true');
  });
});
