import { mount } from '@vue/test-utils';
import { ArrowUpRight, Megaphone, Network } from 'lucide-vue-next';
import { Icon } from '@wod-sdk-beta/fe/foundation/icons';
import { describe, expect, it } from 'vitest';
import PillIcon from '../src/admin/scfdConsole/PillIcon.vue';

describe('pill icon', () => {
  it('draws the glyph’s lucide icon through the SDK Icon, decorative, at the pill size', () => {
    const icon = mount(PillIcon, { props: { name: 'posted' } });
    const svg = icon.get('svg');
    expect(icon.findComponent(Megaphone).exists()).toBe(true);
    expect(svg.attributes()).toMatchObject({ 'aria-hidden': 'true', width: '13', height: '13', 'data-icon': '' });
    expect(svg.attributes('role')).toBeUndefined();
  });

  it('keeps its API: the publisher glyph, a size and attributes from the caller', () => {
    const icon = mount(PillIcon, { props: { name: 'publisher', size: 16 }, attrs: { style: 'opacity: 0.5' } });
    const svg = icon.get('svg');
    expect(icon.findComponent(Network).exists()).toBe(true);
    expect(svg.attributes('style')).toContain('opacity: 0.5');
    expect(svg.attributes('width')).toBe('16');
  });

  it('draws every icon at the one stroke the SDK Icon sets, never a pasted path with its own width', () => {
    const icon = mount(PillIcon, { props: { name: 'external' } });
    const svg = icon.get('svg');
    expect(icon.findComponent(ArrowUpRight).exists()).toBe(true);
    const sdk = mount(Icon, { props: { icon: ArrowUpRight, size: 13 } }).get('svg');
    expect(svg.attributes('stroke-width')).toBe(sdk.attributes('stroke-width'));
    expect(svg.find('path').exists()).toBe(true);
  });
});
