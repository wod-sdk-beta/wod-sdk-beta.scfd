import { flushPromises, mount } from '@vue/test-utils';
import { afterEach, describe, expect, it } from 'vitest';
import { ImageIcon } from 'lucide-vue-next';
import { nextTick } from 'vue';
import { ConsoleLanguage, showConsoleLanguage } from '../src/admin/scfdConsole/ConsoleLanguage';
import { activityLabelOf } from '../src/admin/scfdConsole/ContentSourceActivityCells';
import ContentSourceFilterBar from '../src/admin/scfdConsole/ContentSourceFilterBar.vue';
import PostPills from '../src/admin/scfdConsole/PostPills.vue';
import { updatedWords } from '../src/admin/scfdConsole/RevisionWords';
import { ScfdConsoleKey } from '../src/admin/scfdConsole/ScfdConsole';

const wrappers: ReturnType<typeof mount>[] = [];
afterEach(async () => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
  window.history.replaceState(null, '', '/');
  await showConsoleLanguage(ConsoleLanguage.English);
});

function mountPills(props: InstanceType<typeof PostPills>['$props']) {
  const session = { sectionParts: () => ({ name: 'Events' }) };
  const wrapper = mount(PostPills, { props, global: { provide: { [ScfdConsoleKey as symbol]: session } } });
  wrappers.push(wrapper);
  return wrapper;
}

/** A day's runs and new posts. */
const day = { day: '2026-11-28', runs: { postPreviewCapture: 1, postFollowUpCapture: 3 }, failed: 2, newPosts: 5 };

describe('the words of posts', () => {
  it('names what a revision changed in the reader’s language', async () => {
    const fields = ['title', 'location', 'dates', 'newField'];
    expect(updatedWords(fields)).toBe('the title, the place, the dates and new field changed');
    await showConsoleLanguage(ConsoleLanguage.Russian);
    expect(updatedWords(fields)).toBe('изменено: заголовок, место, даты и new field');
    await showConsoleLanguage(ConsoleLanguage.Uzbek);
    expect(updatedWords(fields)).toBe("sarlavha, joy, sanalar va new field o'zgargan");
  });

  it('counts a day’s runs and posts by the plural rules of the language', async () => {
    const spoken = () =>
      activityLabelOf(day)
        .replace(/\u00a0/g, ' ')
        .replace(/\u2011/g, '-');
    await showConsoleLanguage(ConsoleLanguage.Russian);
    expect(spoken()).toBe('28 ноября · 1 сбор карточек · 3 сбора подробностей · 2 с ошибкой · +5 новых');
    await showConsoleLanguage(ConsoleLanguage.Uzbek);
    expect(spoken()).toBe(
      "28-noyabr · 1 marta kartochkalar yig'ilgan · 3 marta tafsilotlar yig'ilgan · 2 ta xato · +5 ta yangi",
    );
  });

  it('redraws mounted pills in the next language', async () => {
    const wrapper = mountPills({ kind: 'listing', removed: true });
    expect(wrapper.text()).toContain('listing');
    await showConsoleLanguage(ConsoleLanguage.Russian);
    await flushPromises();
    expect(wrapper.text()).toContain('объявление');
    expect(wrapper.text()).toContain('удалено');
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
