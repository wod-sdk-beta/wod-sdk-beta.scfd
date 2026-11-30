import { mount, type VueWrapper } from '@vue/test-utils';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { ref } from 'vue';
import { Card } from '@wow-two-beta/fe/presentation/display';
import type { ScfdConsole } from '../src/admin/scfdConsole/ScfdConsole';
import AccessPanel from '../src/admin/scfdConsole/AccessPanel.vue';

const session = {
  containers: ref([{ id: 'pool-1', kind: 'pool' }]),
  containerId: ref('pool-1'),
  tenants: ref([]),
  pending: ref(false),
  can: () => true,
  isOperator: ref(true),
  createPool: vi.fn(),
} as unknown as ScfdConsole;
vi.mock('../src/admin/scfdConsole/ScfdConsole', () => ({ useScfdConsole: () => session }));

const wrappers: VueWrapper[] = [];
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
});

describe('access panels', () => {
  it('pads both cards through the SDK content step, never a padding class of their own', () => {
    const wrapper = mount(AccessPanel);
    wrappers.push(wrapper);
    const cards = wrapper.findAllComponents(Card);
    expect(cards.map((card) => card.attributes('aria-label'))).toEqual(['This session', 'Workspaces']);
    for (const card of cards) {
      expect(card.props('padding')).toBe('xl');
      expect(String(card.vm.$attrs.class)).not.toMatch(/(^|\s)(sm:)?p[xyts]?-\d/);
    }
  });
});
