import { flushPromises, mount } from '@vue/test-utils';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { ref } from 'vue';
import ContentSourcePanel from '../src/admin/scfdConsole/ContentSourcePanel.vue';
import { ScfdConsoleKey, type ContentSourceTab } from '../src/admin/scfdConsole/ScfdConsole';
import type { ContentSourceOverviewModel } from '../src/contracts';

const wrappers: ReturnType<typeof mount>[] = [];

const TabWidth = 100;
const StripWidth = 250;
const StripContent = 600;
/** The patched metrics, with the descriptors they replaced. */
const patched = new Map<string, PropertyDescriptor | undefined>();
/** Each write to a strip's `scrollLeft`. */
let writes: number[] = [];

/** Lays six 100px tabs in a 250px strip: happy-dom has no layout, so the metrics the panel reads are stubbed. */
function stubLayout() {
  const define = (name: string, descriptor: PropertyDescriptor) => {
    patched.set(name, Object.getOwnPropertyDescriptor(HTMLElement.prototype, name));
    Object.defineProperty(HTMLElement.prototype, name, { configurable: true, ...descriptor });
  };
  const isTab = (el: Element) => el.getAttribute('role') === 'tab';
  define('offsetLeft', {
    get(this: HTMLElement) {
      return isTab(this) ? Array.from(this.parentElement?.children ?? []).indexOf(this) * TabWidth : 0;
    },
  });
  define('offsetWidth', {
    get(this: HTMLElement) {
      return isTab(this) ? TabWidth : 0;
    },
  });
  define('clientWidth', {
    get(this: HTMLElement) {
      return this.getAttribute('role') === 'tablist' ? StripWidth : 0;
    },
  });
  define('scrollWidth', {
    get(this: HTMLElement) {
      return this.getAttribute('role') === 'tablist' ? StripContent : 0;
    },
  });
  const positions = new WeakMap<HTMLElement, number>();
  define('scrollLeft', {
    get(this: HTMLElement) {
      return positions.get(this) ?? 0;
    },
    set(this: HTMLElement, value: number) {
      writes.push(value);
      positions.set(this, value);
      this.dispatchEvent(new Event('scroll'));
    },
  });
}

beforeEach(() => {
  writes = [];
  stubLayout();
});
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
  for (const [name, descriptor] of patched) {
    if (descriptor) Object.defineProperty(HTMLElement.prototype, name, descriptor);
    else delete (HTMLElement.prototype as unknown as Record<string, unknown>)[name];
  }
  patched.clear();
});

const source = {
  contentSourceId: 'source-1',
  isAvailable: true,
  name: 'Afisha.uz',
  key: 'www_afisha_uz',
  platformInstanceType: 'other',
  url: 'https://www.afisha.uz/',
  readMethod: 'page',
  postCount: 88,
  processedCount: 12,
  sections: [],
} as unknown as ContentSourceOverviewModel;

/** A source with all six tabs: Overview, Posts, Processed, Pipelines, Runs and Settings. */
async function mountPanel(tab: ContentSourceTab) {
  const session = {
    overviewState: ref('ready'),
    navigation: ref({ href: () => '/', go: vi.fn() }),
    canOperate: ref(true),
    can: () => true,
    client: ref({ pipelineStages: true, listContentSourceRuns: () => new Promise(() => {}) }),
    overviewOf: () => source,
    contentSourceOf: () => undefined,
    refresh: vi.fn(),
  };
  const wrapper = mount(ContentSourcePanel, {
    props: { contentSourceId: 'source-1', tab },
    attachTo: document.body,
    global: {
      provide: { [ScfdConsoleKey as symbol]: session },
      stubs: {
        ContentSourceHeader: true,
        ContentSourceOverviewTab: true,
        ContentSourcePostsTab: true,
        ContentSourceProcessedTab: true,
        ContentSourcePipelinesTab: true,
        ContentSourceRunsTab: true,
        ContentSourceSettingsTab: true,
      },
    },
  });
  wrappers.push(wrapper);
  await flushPromises();
  return { wrapper, session };
}

const strip = (wrapper: ReturnType<typeof mount>) => wrapper.find('[role="tablist"]').element as HTMLElement;

describe('source tab strip', () => {
  it('lists the six tabs, with no count in a label, in a strip that scrolls on its own with a hidden scrollbar', async () => {
    const { wrapper } = await mountPanel('overview');
    expect(wrapper.findAll('[role="tab"]').map((tab) => tab.text().replace(/\s+/g, ' '))).toEqual([
      'Overview',
      'Posts',
      'Processed',
      'Pipelines',
      'Runs',
      'Settings',
    ]);
    const classes = wrapper.find('[role="tablist"]').classes();
    expect(classes).toEqual(
      expect.arrayContaining(['relative', 'overflow-x-auto', 'overflow-y-hidden', '[scrollbar-width:none]']),
    );
    expect(classes).toContain('[&::-webkit-scrollbar]:hidden');
  });

  it('draws the labels one step smaller on a phone, keeping the six tabs and their size from tablets up', async () => {
    const { wrapper } = await mountPanel('overview');
    const tabs = wrapper.findAll('[role="tab"]');
    expect(tabs).toHaveLength(6);
    for (const tab of tabs) expect(tab.classes()).toEqual(expect.arrayContaining(['text-sm', 'phone:text-xs']));
  });

  it('centers a far open tab by setting the strip scrollLeft on mount, and never scrolls the page', async () => {
    const intoView = vi.fn();
    Element.prototype.scrollIntoView = intoView;
    const pageScroll = vi.spyOn(window, 'scrollTo').mockImplementation(() => {});
    const { wrapper } = await mountPanel('pipelines');
    // Pipelines starts at 300 and is 100 wide, so centering it in the 250px strip puts 225 to its left.
    expect(writes).toEqual([225]);
    expect(strip(wrapper).scrollLeft).toBe(225);
    expect(intoView).not.toHaveBeenCalled();
    expect(pageScroll).not.toHaveBeenCalled();
  });

  it('follows the open tab when it changes and stops at the end of the strip', async () => {
    const intoView = vi.fn();
    Element.prototype.scrollIntoView = intoView;
    const pageScroll = vi.spyOn(window, 'scrollTo').mockImplementation(() => {});
    const { wrapper } = await mountPanel('overview');
    expect(writes).toEqual([]);

    await wrapper.setProps({ tab: 'runs' });
    await flushPromises();
    expect(strip(wrapper).scrollLeft).toBe(325);

    await wrapper.setProps({ tab: 'settings' });
    await flushPromises();
    expect(strip(wrapper).scrollLeft).toBe(StripContent - StripWidth);

    await wrapper.setProps({ tab: 'overview' });
    await flushPromises();
    expect(strip(wrapper).scrollLeft).toBe(0);
    expect(intoView).not.toHaveBeenCalled();
    expect(pageScroll).not.toHaveBeenCalled();
  });

  it('fades only the edge that has more tabs beyond it', async () => {
    const { wrapper } = await mountPanel('overview');
    const maskOf = () => (strip(wrapper).style as unknown as Record<string, string>)['maskImage'] ?? '';
    expect(maskOf()).toBe('linear-gradient(to right, #000 calc(100% - 1.75rem), transparent)');

    await wrapper.setProps({ tab: 'pipelines' });
    await flushPromises();
    expect(maskOf()).toContain('transparent, #000 1.75rem, #000 calc(100% - 1.75rem), transparent');

    await wrapper.setProps({ tab: 'settings' });
    await flushPromises();
    expect(maskOf()).toBe('linear-gradient(to right, transparent, #000 1.75rem)');
  });

  it('stays keyboard reachable: every tab is a button and the open one is selected', async () => {
    const { wrapper } = await mountPanel('runs');
    const tabs = wrapper.findAll('[role="tab"]');
    expect(tabs.every((tab) => tab.element.tagName === 'BUTTON')).toBe(true);
    expect(tabs.filter((tab) => tab.attributes('aria-selected') === 'true').map((tab) => tab.text())).toEqual(['Runs']);
  });
});
