import { mount } from '@vue/test-utils';
import { afterEach, describe, expect, it } from 'vitest';
import { ScfdConsoleKey } from '../src/admin/scfdConsole/ScfdConsole';
import PostPills from '../src/admin/scfdConsole/PostPills.vue';

const wrappers: ReturnType<typeof mount>[] = [];
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
});

/** Mounts the pills over a session whose section is named `section`. */
function mountPills(props: InstanceType<typeof PostPills>['$props'] = {}, section = 'Events') {
  const session = { sectionParts: () => ({ name: section, locale: 'en' }) };
  const wrapper = mount(PostPills, {
    props: { kind: 'event', pipelineId: 'pipeline-1', sourceName: 'Uzexpocentre', ...props },
    global: { provide: { [ScfdConsoleKey as symbol]: session } },
  });
  wrappers.push(wrapper);
  return wrapper;
}

/** The text of every pill the row draws, left to right. */
const pillsOf = (wrapper: ReturnType<typeof mountPills>) =>
  wrapper.findAll('[data-variant], [data-post-language]').map((pill) => pill.text());

describe('post pills', () => {
  it('draws the kind, section, language and source, in that order', () => {
    expect(pillsOf(mountPills())).toEqual(['event', 'events', 'english', 'uzexpocentre']);
  });

  it('keeps a card’s pills on one line, and lets the detail page’s row wrap', () => {
    expect(mountPills().classes()).toContain('flex-nowrap');
    expect(mountPills().classes()).not.toContain('flex-wrap');
    expect(mountPills({ wrap: true }).classes()).toContain('flex-wrap');
    expect(mountPills({ wrap: true }).classes()).not.toContain('flex-nowrap');
  });

  it('draws no pill for a blank section or source name', () => {
    expect(pillsOf(mountPills({ sourceName: '   ' }, '  '))).toEqual(['event', 'english']);
  });

  it('draws nothing at all when every label is blank', () => {
    const wrapper = mountPills({ kind: undefined, language: 'und', sourceName: '' }, '');
    expect(wrapper.find('[data-variant]').exists()).toBe(false);
  });
});
