import { afterEach, describe, expect, it } from 'vitest';
import { mount, type VueWrapper } from '@vue/test-utils';
import { defineComponent, h, ref } from 'vue';
import type { ContentSourcePostFilters, ContentSourcePostSortType } from '../src/contracts';
import ContentSourceFilterBar from '../src/admin/scfdConsole/ContentSourceFilterBar.vue';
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
  it('keeps the sort track inside its strip at any width: it shrinks to its parent and its pills scroll inside it', () => {
    const search = ref('');
    const filters = ref<ContentSourcePostFilters>({});
    const sort = ref<ContentSourcePostSortType>('posted');
    const Host = defineComponent(
      () => () =>
        h(ContentSourceFilterBar, {
          matched: 3,
          total: 3,
          syncsAddress: false,
          search: search.value,
          filters: filters.value,
          sort: sort.value,
        }),
    );
    const wrapper = mount(Host, { attachTo: document.body });
    wrappers.push(wrapper);
    const track = wrapper.get('[role="group"][aria-label="Sort posts"]');
    // The track may never hold its content width against a narrower strip (a 312px track in the 296px strip at 320px).
    expect(track.classes()).not.toContain('shrink-0');
    expect(track.classes()).not.toContain('flex-wrap');
    expect(track.classes()).toEqual(
      expect.arrayContaining(['max-w-full', 'min-w-0', 'flex-nowrap', 'overflow-x-auto']),
    );
    // The pills keep their size and scroll inside the track instead of squeezing their labels.
    const pills = track.findAll('[data-filter-option]');
    expect(pills.map((pill) => pill.attributes('data-filter-option'))).toEqual(['posted', 'collected', 'deleted']);
    for (const pill of pills) expect(pill.classes()).toContain('shrink-0');
  });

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
