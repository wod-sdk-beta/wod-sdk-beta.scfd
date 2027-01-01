import { mount } from '@vue/test-utils';
import { afterEach, describe, expect, it } from 'vitest';
import { ImageIcon } from 'lucide-vue-next';
import { nextTick } from 'vue';
import { activityLabelOf } from '../src/admin/scfdConsole/ContentSourceActivityCells';
import ContentSourceFilterBar from '../src/admin/scfdConsole/ContentSourceFilterBar.vue';
import PostPills from '../src/admin/scfdConsole/PostPills.vue';
import { updatedWords } from '../src/admin/scfdConsole/RevisionWords';
import { ScfdConsoleKey } from '../src/admin/scfdConsole/ScfdConsole';

const wrappers: ReturnType<typeof mount>[] = [];
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
  window.history.replaceState(null, '', '/');
});

function mountPills(props: InstanceType<typeof PostPills>['$props']) {
  const session = { sectionParts: () => ({ name: 'Events' }) };
  const wrapper = mount(PostPills, { props, global: { provide: { [ScfdConsoleKey as symbol]: session } } });
  wrappers.push(wrapper);
  return wrapper;
}

describe('the words of posts', () => {
  it('names what a revision changed', () => {
    const fields = ['title', 'location', 'dates', 'newField'];
    expect(updatedWords(fields)).toBe('the title, the place, the dates and new field changed');
  });

  it('counts a day’s runs and posts', () => {
    const runs = { postPreviewCapture: 1, postFollowUpCapture: 3 };
    const label = activityLabelOf({ day: '2026-11-28', runs, failed: 2, newPosts: 5 }).replace(/\u00a0/g, ' ');
    expect(label).toBe('28 Nov · 1 post preview capture · 3 post followup capture · 2 failed · +5 new');
  });
});

describe('a section’s glyph', () => {
  it('follows a publisher category’s key, whatever the category is called', () => {
    const wrapper = mountPills({ publisherCategory: 'Выставки', publisherCategoryKey: 'exhibitions' });
    expect(wrapper.findComponent(ImageIcon).exists()).toBe(true);
  });

  it('follows a filter option’s key, whatever the option is called', async () => {
    const wrapper = mount(ContentSourceFilterBar, {
      attachTo: document.body,
      props: {
        facets: [{ key: 'section', options: [{ value: 'exhibitions', label: 'Выставки', count: 2 }] }],
        matched: 2,
        total: 2,
        search: '',
        filters: {},
        sort: 'posted',
      },
    });
    wrappers.push(wrapper);
    await wrapper.get('button[aria-expanded]').trigger('click');
    await nextTick();
    expect(wrapper.get('[data-filter-option="exhibitions"]').findComponent(ImageIcon).exists()).toBe(true);
  });
});
