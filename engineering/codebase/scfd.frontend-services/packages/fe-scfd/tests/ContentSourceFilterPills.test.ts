import { afterEach, describe, expect, it } from 'vitest';
import { mount, type VueWrapper } from '@vue/test-utils';
import { defineComponent, h, ref } from 'vue';
import ContentSourceFilterPills from '../src/admin/scfdConsole/ContentSourceFilterPills.vue';
import type { GlyphName } from '../src/admin/scfdConsole/PostGlyphs';

const wrappers: VueWrapper[] = [];
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
});

const states: { value: string; label: string; count?: number; icon: GlyphName }[] = [
  { value: 'all', label: 'All', icon: 'all' },
  { value: 'attention', label: 'Needs attention', icon: 'attention' },
];

/** The pills under a host that holds their model, as a bar does. */
function renderPills(props: { isSingle?: boolean; isCounting?: boolean; items?: typeof states } = {}) {
  const model = ref<readonly string[]>(['all']);
  const Host = defineComponent(
    () => () =>
      h(ContentSourceFilterPills, {
        label: 'Filter runs',
        items: props.items ?? states,
        isSingle: props.isSingle ?? true,
        isCounting: props.isCounting ?? false,
        modelValue: model.value,
        'onUpdate:modelValue': (value: readonly string[]) => (model.value = value),
      }),
  );
  const wrapper = mount(Host, { attachTo: document.body });
  wrappers.push(wrapper);
  return { wrapper, model };
}

describe('ContentSourceFilterPills', () => {
  it('shows a stand-in, never a zero, for an option whose count is still on its way', () => {
    const { wrapper } = renderPills({ isCounting: true });
    expect(wrapper.findAll('[data-count-stand-in]')).toHaveLength(2);
    expect(wrapper.findAll('button').map((pill) => pill.attributes('aria-label'))).toEqual(['All', 'Needs attention']);
    const counted = renderPills({
      isCounting: true,
      items: [
        { ...states[0]!, count: 8 },
        { ...states[1]!, count: 0 },
      ],
    });
    expect(counted.wrapper.find('[data-count-stand-in]').exists()).toBe(false);
    expect(counted.wrapper.findAll('button').map((pill) => pill.text())).toEqual(['All 8', 'Needs attention 0']);
  });

  it('holds one value in single mode, and a press on the chosen one keeps it', async () => {
    const { wrapper, model } = renderPills();
    await wrapper.get('[data-filter-option="attention"]').trigger('click');
    expect(model.value).toEqual(['attention']);
    await wrapper.get('[data-filter-option="attention"]').trigger('click');
    expect(model.value).toEqual(['attention']);
  });
});
