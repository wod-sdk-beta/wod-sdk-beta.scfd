import { shallowRef } from 'vue';
import { mount } from '@vue/test-utils';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { Card } from '@wow-two-beta/fe/presentation/display';
import type { ScfdConsole } from '../src/admin/scfdConsole/ScfdConsole';
import type { SourceOverviewModel } from '../src/contracts';
import SourcePipelinesTab from '../src/admin/scfdConsole/SourcePipelinesTab.vue';

let session: ScfdConsole;
vi.mock('../src/admin/scfdConsole/ScfdConsole', () => ({ useScfdConsole: () => session }));
const wrappers: ReturnType<typeof mount>[] = [];
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
});

const source = {
  sourceId: 'instagram',
  name: 'Teplo Store',
  family: 'instagram',
  sections: [],
} as unknown as SourceOverviewModel;

function show() {
  session = {
    capabilities: shallowRef({}),
    client: shallowRef(undefined),
    focusedPipelineId: shallowRef(''),
    canReadProcessed: shallowRef(true),
    canOperate: shallowRef(false),
    pending: shallowRef(false),
    canWrite: () => false,
    sectionLabel: () => '',
    sourceOf: () => ({ modelProcessing: 'auto' }),
    updateSource: vi.fn(),
  } as unknown as ScfdConsole;
  const wrapper = mount(SourcePipelinesTab, {
    props: { source },
    global: { stubs: { SourceProfilePipelines: true, ConsoleLink: { template: '<a><slot /></a>' } } },
  });
  wrappers.push(wrapper);
  return wrapper;
}

describe('Post Content Processing on an Instagram source', () => {
  it('is an SDK content card like the Capture card beside it, never hand-padded', () => {
    const wrapper = show();
    const card = wrapper
      .findAllComponents(Card)
      .find((item) => item.findAll('h3').some((heading) => heading.text() === 'Post Content Processing'));
    expect(card).toBeDefined();
    expect(card!.props()).toMatchObject({ padding: 'xl', radius: '2xl' });
    expect(card!.classes()).not.toContain('p-4');
    expect(card!.classes()).not.toContain('sm:p-5');
    expect(card!.element.closest('article')).not.toBeNull();
    expect(card!.text()).toContain('New posts are queued for tagging automatically.');
  });
});
