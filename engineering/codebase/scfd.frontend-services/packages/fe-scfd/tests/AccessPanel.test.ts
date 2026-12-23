import { mount, type VueWrapper } from '@vue/test-utils';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { ref } from 'vue';
import { Card } from '@wod-sdk-beta/fe/presentation/display';
import type { ScfdConsole } from '../src/admin/scfdConsole/ScfdConsole';
import AccessPanel from '../src/admin/scfdConsole/AccessPanel.vue';
import { ScfdScopeConstants, type ScfdScope } from '../src/contracts';

const sessionOf = (isKnown: boolean, held: readonly ScfdScope[]) =>
  ({
    tenants: ref([]),
    can: (scope: ScfdScope) => held.includes(scope),
    canOperate: ref(true),
    arePermissionsKnown: ref(isKnown),
  }) as unknown as ScfdConsole;
const everyScope = Object.values(ScfdScopeConstants);
let session = sessionOf(true, everyScope);
vi.mock('../src/admin/scfdConsole/ScfdConsole', () => ({ useScfdConsole: () => session }));

const wrappers: VueWrapper[] = [];
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
  session = sessionOf(true, everyScope);
});

describe('access panels', () => {
  it('pads the card through the SDK content step, never a padding class of their own', () => {
    const wrapper = mount(AccessPanel);
    wrappers.push(wrapper);
    const cards = wrapper.findAllComponents(Card);
    expect(cards.map((card) => card.attributes('aria-label'))).toEqual(['This session']);
    for (const card of cards) {
      expect(card.props('padding')).toBe('xl');
      expect(String(card.vm.$attrs.class)).not.toMatch(/(^|\s)(sm:)?p[xyts]?-\d/);
    }
  });

  it('lists what a session with known permissions may do, and what it may not', () => {
    session = sessionOf(true, ['posts:read']);
    const wrapper = mount(AccessPanel);
    wrappers.push(wrapper);
    expect(wrapper.get('[aria-label="Allowed"]').text()).toBe('Read collected posts');
    expect(wrapper.get('[aria-label="Not allowed"]').text()).toContain('Register subscribers');
    expect(wrapper.text()).not.toContain('the server decides');
  });

  it('promises nothing while the permissions are not known, and says the server decides', () => {
    session = sessionOf(false, everyScope);
    const wrapper = mount(AccessPanel);
    wrappers.push(wrapper);
    expect(wrapper.text()).toContain('the server decides');
    expect(wrapper.text()).not.toContain('You can');
    expect(wrapper.find('[aria-label="Allowed"]').exists()).toBe(false);
  });
});
