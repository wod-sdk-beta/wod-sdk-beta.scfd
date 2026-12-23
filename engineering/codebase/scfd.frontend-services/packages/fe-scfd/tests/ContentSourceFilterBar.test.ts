import { afterEach, describe, expect, it } from 'vitest';
import { mount, type VueWrapper } from '@vue/test-utils';
import { defineComponent, h, nextTick, ref } from 'vue';
import { Tag } from '@wod-sdk-beta/fe/presentation/display';
import type { ContentSourcePostFacet, ContentSourcePostFilters, ContentSourcePostSortType } from '../src/contracts';
import ContentSourceFilterBar from '../src/admin/scfdConsole/ContentSourceFilterBar.vue';

const facets: ContentSourcePostFacet[] = [
  {
    key: 'type',
    options: [
      { value: 'event', label: 'Event', count: 3 },
      { value: 'news', label: 'News', count: 0 },
    ],
  },
  { key: 'section', options: [{ value: 's1', label: 'Fashion', count: 2 }] },
  { key: 'language', options: [{ value: 'ru', label: 'Russian', count: 3 }] },
  {
    key: 'availability',
    options: [
      { value: 'live', label: 'Live', count: 2 },
      { value: 'gone', label: 'Gone', count: 1 },
    ],
  },
];

const wrappers: VueWrapper[] = [];
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
  window.history.replaceState(null, '', '/');
});

function render(
  initial: { search?: string; filters?: ContentSourcePostFilters; sort?: ContentSourcePostSortType } = {},
) {
  const search = ref(initial.search ?? '');
  const filters = ref<ContentSourcePostFilters>(initial.filters ?? {});
  const sort = ref<ContentSourcePostSortType>(initial.sort ?? 'posted');
  const Host = defineComponent(
    () => () =>
      h(ContentSourceFilterBar, {
        facets,
        matched: 3,
        total: 5,
        search: search.value,
        'onUpdate:search': (value: string) => (search.value = value),
        filters: filters.value,
        'onUpdate:filters': (value: ContentSourcePostFilters) => (filters.value = value),
        sort: sort.value,
        'onUpdate:sort': (value: ContentSourcePostSortType) => (sort.value = value),
      }),
  );
  const wrapper = mount(Host, { attachTo: document.body });
  wrappers.push(wrapper);
  return { wrapper, search, filters, sort };
}

describe('ContentSourceFilterBar', () => {
  it('shows every type option with its count, zero counts kept, and the three sorts', () => {
    const { wrapper } = render();
    const options = wrapper.findAll('[data-filter-option]').map((option) => option.attributes('data-filter-option'));
    expect(options).toEqual(expect.arrayContaining(['event', 'news', 'posted', 'collected', 'deleted']));
    expect(wrapper.get('[data-filter-option="news"]').attributes('aria-label')).toBe('News 0');
  });

  it('insets smaller borderless option pills inside one field-height track, like a segmented control', () => {
    const { wrapper } = render();
    const track = wrapper.get('[role="group"][aria-label="Sort posts"]');
    expect(track.classes()).toEqual(
      expect.arrayContaining([
        'h-10',
        'pointer-coarse:min-h-11',
        'rounded-full',
        'border',
        'border-input',
        'bg-field',
        'p-0.75',
        'gap-1',
        '[&>*]:rounded-full!',
        '[--coarse-hit-gap-x:6px]',
      ]),
    );
    expect(track.classes()).not.toContain('[--coarse-hit-gap-x:10px]');
    const chosen = track.get('[data-filter-option="posted"]');
    const idle = track.get('[data-filter-option="collected"]');
    expect(chosen.attributes('data-pressed')).toBe('true');
    expect(idle.attributes('data-pressed')).toBe('false');
    for (const option of [chosen, idle]) {
      expect(option.classes()).toEqual(
        expect.arrayContaining([
          'h-8',
          'pointer-coarse:min-h-9',
          'text-muted-foreground',
          'hover:text-foreground',
          'data-[pressed=true]:bg-foreground',
          'data-[pressed=true]:text-background',
        ]),
      );
      expect(option.classes()).not.toContain('border-input');
      expect(option.classes()).not.toContain('bg-background');
      expect(option.classes()).not.toContain('min-h-8');
    }
    // A zero-count option stays, muted, until it is chosen.
    expect(wrapper.get('[data-filter-option="news"]').classes()).toContain('opacity-60');
    expect(wrapper.get('[data-filter-option="event"]').classes()).not.toContain('opacity-60');
  });

  it('chooses several types and a sort, and writes only its own keys to the address', async () => {
    window.history.replaceState(null, '', '/sources/a?tab=posts');
    const { wrapper, filters, sort } = render();
    await wrapper.get('[data-filter-option="event"]').trigger('click');
    await wrapper.get('[data-filter-option="news"]').trigger('click');
    await wrapper.get('[data-filter-option="deleted"]').trigger('click');
    await nextTick();
    expect(filters.value).toEqual({ type: ['event', 'news'] });
    expect(sort.value).toBe('deleted');
    const params = new URLSearchParams(window.location.search);
    expect(params.get('tab')).toBe('posts');
    expect(params.getAll('type')).toEqual(['event', 'news']);
    expect(params.get('sort')).toBe('deleted');
  });

  it('reads a shared address on mount and leaves the default sort out of it', async () => {
    window.history.replaceState(null, '', '/sources/a?q=show&language=ru&availability=gone');
    const { search, filters, sort } = render({ sort: 'collected' });
    await nextTick();
    expect(search.value).toBe('show');
    expect(filters.value).toEqual({ language: ['ru'], availability: ['gone'] });
    expect(sort.value).toBe('posted');
    expect(new URLSearchParams(window.location.search).has('sort')).toBe(false);
  });

  it('shows applied advanced filters as removable pills, and clear keeps the sort', async () => {
    const { wrapper, search, filters, sort } = render({
      search: 'show',
      filters: { type: ['event'], section: ['s1'], availability: ['gone'] },
      sort: 'collected',
    });
    const pills = wrapper.findAllComponents(Tag);
    expect(pills.map((pill) => pill.text())).toEqual(['Section: Fashion', 'Availability: Gone']);
    expect(pills.map((pill) => pill.props('shape'))).toEqual(['pill', 'pill']);
    await pills[0]!.get('button[aria-label="Remove Section: Fashion filter"]').trigger('click');
    expect(filters.value).toEqual({ type: ['event'], section: [], availability: ['gone'] });
    await wrapper.get('[data-filter-summary-clear]').trigger('click');
    expect(search.value).toBe('');
    expect(filters.value).toEqual({});
    expect(sort.value).toBe('collected');
  });
});
