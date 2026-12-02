import { shallowRef } from 'vue';
import { mount } from '@vue/test-utils';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { FocusRing } from '@wow-two-beta/fe/foundation/styles';
import type { RunModel } from '../src/contracts';
import type { ScfdConsole } from '../src/admin/scfdConsole/ScfdConsole';
import RunFacts from '../src/admin/scfdConsole/RunFacts.vue';
import { dateTimeOf } from '../src/admin/scfdConsole/SourceWords';

let session: ScfdConsole;
vi.mock('../src/admin/scfdConsole/ScfdConsole', () => ({ useScfdConsole: () => session }));
const wrappers: ReturnType<typeof mount>[] = [];
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
});

const run: RunModel = {
  id: 'run-1',
  containerId: 'container-1',
  pipelineId: 'pipeline-1',
  kind: 'postFollowUpCapture',
  trigger: 'schedule',
  status: 'completed',
  queuedAtUtc: '2026-11-10T08:10:00Z',
  startedAtUtc: '2026-11-10T08:12:00Z',
  finishedAtUtc: '2026-11-10T08:16:30Z',
  captured: 4,
  unchanged: 2,
  discovered: 0,
  failed: 1,
  pages: 0,
  requests: 7,
  bytes: 0,
};

function show(props: InstanceType<typeof RunFacts>['$props']) {
  session = {
    navigation: shallowRef({ href: (place: { kind: string }) => `/#/${place.kind}`, go: vi.fn() }),
  } as unknown as ScfdConsole;
  const wrapper = mount(RunFacts, { props });
  wrappers.push(wrapper);
  return wrapper;
}

function fact(wrapper: ReturnType<typeof mount>, key: string) {
  return wrapper.find(`[data-fact="${key}"]`);
}

describe('run facts', () => {
  it('shows when the run started, how long it took, what queued it, what it did and its requests', () => {
    const wrapper = show({ run });
    const ran = fact(wrapper, 'ran');
    expect(ran.get('dt').text()).toBe('Ran');
    expect(ran.get('time').attributes('datetime')).toBe(run.startedAtUtc);
    expect(ran.get('time').text()).toBe(dateTimeOf(run.startedAtUtc));
    expect(fact(wrapper, 'duration').text()).toContain('4m 30s');
    expect(fact(wrapper, 'trigger').text()).toContain('schedule');
    expect(fact(wrapper, 'result').text()).toContain('4 captured · 2 unchanged · 1 failed');
    expect(fact(wrapper, 'requests').text()).toContain('7');
    expect(wrapper.find('a').exists()).toBe(false);
  });

  it('reads the queue time until the run starts, and no duration while it runs', () => {
    const wrapper = show({
      run: { ...run, status: 'queued', startedAtUtc: undefined, finishedAtUtc: undefined, trigger: undefined },
    });
    expect(fact(wrapper, 'ran').get('dt').text()).toBe('Queued');
    expect(fact(wrapper, 'ran').get('time').attributes('datetime')).toBe(run.queuedAtUtc);
    expect(fact(wrapper, 'duration').exists()).toBe(false);
    expect(fact(wrapper, 'trigger').exists()).toBe(false);
  });

  it('links the time to the run and leaves the requests out when compact', () => {
    const wrapper = show({ run, compact: true, to: { kind: 'pipeline', id: 'pipeline-1', run: 'run-1' } });
    const link = fact(wrapper, 'ran').get('a');
    expect(link.attributes('href')).toBe('/#/pipeline');
    expect(link.attributes('aria-label')).toContain('Open the run');
    expect(link.classes()).toEqual(expect.arrayContaining(FocusRing.Default.split(' ')));
    expect(fact(wrapper, 'requests').exists()).toBe(false);
  });
});
