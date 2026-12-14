import { mount } from '@vue/test-utils';
import { afterEach, describe, expect, it } from 'vitest';
import ContentSourceAvatar from '../src/admin/scfdConsole/ContentSourceAvatar.vue';

const wrappers: ReturnType<typeof mount>[] = [];
const own = 'https://www.afisha.uz/favicon.ico';
const brand = 'https://afisha.example/favicon.png';

function render(props: { platformInstanceType: string; faviconUrl?: string; brandFaviconUrl?: string }) {
  const wrapper = mount(ContentSourceAvatar, { props: { name: 'afisha Uzbekistan', size: 'md', ...props } });
  wrappers.push(wrapper);
  return wrapper;
}

afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
});

describe('ContentSourceAvatar', () => {
  it('shows the name’s initial on the primary tile when no favicon is known', () => {
    const tile = render({ platformInstanceType: 'other' }).get('[data-source-avatar]');
    expect(tile.text()).toBe('A');
    expect(tile.find('img').exists()).toBe(false);
    expect(tile.classes()).toEqual(
      expect.arrayContaining([
        'size-10',
        'rounded-xl',
        'bg-card',
        'from-primary-soft',
        'to-primary-soft',
        'text-primary',
      ]),
    );
    expect(tile.attributes('aria-hidden')).toBe('true');
  });

  it('draws no channel badge and no read-method words: the type is named elsewhere', () => {
    for (const platformInstanceType of ['other', 'telegram', 'instagram']) {
      const wrapper = render({ platformInstanceType });
      expect(wrapper.find('[data-channel]').exists()).toBe(false);
      expect(wrapper.find('svg').exists()).toBe(false);
      expect(wrapper.find('.sr-only').exists()).toBe(false);
    }
  });

  it('shows a website’s own favicon first, then the brand favicon, then the initial', async () => {
    const wrapper = render({ platformInstanceType: 'other', faviconUrl: own, brandFaviconUrl: brand });
    expect(wrapper.get('[data-source-avatar] img').attributes('src')).toBe(own);
    await wrapper.get('[data-source-avatar] img').trigger('error');
    expect(wrapper.get('[data-source-avatar] img').attributes('src')).toBe(brand);
    await wrapper.get('[data-source-avatar] img').trigger('error');
    expect(wrapper.find('[data-source-avatar] img').exists()).toBe(false);
    expect(wrapper.get('[data-source-avatar]').text()).toBe('A');
  });

  it('shows the brand favicon, never the channel’s own picture, for Telegram and Instagram', () => {
    for (const platformInstanceType of ['telegram', 'instagram']) {
      expect(
        render({ platformInstanceType, faviconUrl: own, brandFaviconUrl: brand }).get('img').attributes('src'),
      ).toBe(brand);
      expect(render({ platformInstanceType, faviconUrl: own }).find('img').exists()).toBe(false);
    }
  });

  it('renders slot content inside the tile, last', () => {
    const wrapper = mount(ContentSourceAvatar, {
      props: { platformInstanceType: 'other', name: 'afisha Uzbekistan', size: 'md' },
      slots: { default: '<span data-overlay>open</span>' },
    });
    wrappers.push(wrapper);
    const tile = wrapper.get('[data-source-avatar]');
    expect(tile.find('[data-overlay]').exists()).toBe(true);
    expect(tile.element.lastElementChild!.hasAttribute('data-overlay')).toBe(true);
  });
});
