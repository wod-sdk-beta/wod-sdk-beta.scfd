import { flushPromises, mount, type VueWrapper } from '@vue/test-utils';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { computed, ref, shallowRef } from 'vue';
import type { ConsolePlace, ScfdConsole } from '../src/admin/scfdConsole/ScfdConsole';
import HomePanel from '../src/admin/scfdConsole/HomePanel.vue';
import ReadFailure from '../src/admin/scfdConsole/ReadFailure.vue';
import type { PipelineModel, RunModel, ContentSourceOverviewModel, SubscriptionModel } from '../src/contracts';
import { FetchOutcomeType } from '../src/contracts';

let session: ScfdConsole;
vi.mock('../src/admin/scfdConsole/ScfdConsole', () => ({ useScfdConsole: () => session }));

const wrappers: VueWrapper[] = [];
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
});

type ReadState = 'loading' | 'ready' | 'unavailable' | 'stale';

const pipeline = { id: 'fashion', contentSourceId: 'afisha' } as PipelineModel;

function runOf(id: string, status: RunModel['status'], extra: Partial<RunModel> = {}): RunModel {
  return {
    id,
    pipelineId: 'fashion',
    type: 'postPreviewCapture',
    triggerType: 'schedule',
    isAttentionNeeded: status === 'failed',
    status,
    queuedAtUtc: '2026-11-28T10:00:00Z',
    finishedAtUtc: '2026-11-28T10:05:00Z',
    captured: 0,
    unchanged: 0,
    discovered: 23,
    failed: 0,
    pages: 5,
    requests: 5,
    bytes: 0,
    ...extra,
  };
}

const troubled: ContentSourceOverviewModel = {
  contentSourceId: 'afisha',
  isAvailable: true,
  name: 'Afisha.uz',
  key: 'afisha_uz',
  platformInstanceType: 'other',
  url: 'https://afisha.uz/',
  readMethod: 'page',
  status: 'needsAttention',
  contentSourceStatus: 'active',
  newPostsDaily: [],
  sections: [],
  lastPostFollowUpCapture: {
    runId: 'run-failed',
    pipelineId: 'fashion',
    triggerType: 'schedule',
    at: '2026-11-28T10:05:00Z',
    status: 'failed',
    newPosts: 0,
    found: 0,
  },
  health: {
    hostKey: 'afisha.uz',
    minDelayMs: 5000,
    consecutiveFailures: 3,
    pausedUntil: new Date(Date.now() + 3_600_000).toISOString(),
    pauseReasonType: FetchOutcomeType.RateLimited,
  },
};

interface Setup {
  overviewState?: ReadState;
  pipelineState?: ReadState;
  runState?: ReadState;
  subscriptionState?: ReadState;
  overviews?: ContentSourceOverviewModel[];
  runs?: RunModel[];
  subscriptions?: SubscriptionModel[];
}

/** A place's address: a source's run at `/sources/{id}/runs/{run}`, any other place at `/{kind}`. */
function hrefOf(place: ConsolePlace) {
  if (place.kind !== 'source') return `/${place.kind}`;
  return `/sources/${place.id}${place.run ? `/runs/${place.run}` : ''}`;
}

/** Mounts Home over a session whose reads stand where `setup` says. */
async function mountHome(setup: Setup = {}) {
  const go = vi.fn();
  const overviewState = ref<ReadState>(setup.overviewState ?? 'ready');
  session = {
    runs: computed(() => setup.runs ?? []),
    overviews: shallowRef(setup.overviews ?? []),
    overviewState,
    subscriptions: computed(() => setup.subscriptions ?? []),
    pipelines: shallowRef(setup.pipelineState === 'unavailable' ? [] : [pipeline]),
    pipelineState: ref<ReadState>(setup.pipelineState ?? 'ready'),
    subscriptionState: ref<ReadState>(setup.subscriptionState ?? 'ready'),
    localWorkerEnabled: computed(() => undefined),
    navigation: computed(() => ({ href: hrefOf, go })),
    can: () => true,
    pending: ref(false),
    createPool: vi.fn(),
    refresh: vi.fn(async () => undefined),
    runsState: ref<ReadState>(setup.runState ?? 'ready'),
    pipelineOf: (id: string) => (id === 'fashion' ? pipeline : undefined),
    sourceName: () => 'Afisha.uz',
    sectionLabel: () => 'Fashion',
  } as unknown as ScfdConsole;
  const wrapper = mount(HomePanel, { attachTo: document.body });
  wrappers.push(wrapper);
  await flushPromises();
  return { wrapper, go };
}

/** The value a health card shows under its label. */
function valueOf(wrapper: VueWrapper, label: string) {
  const card = wrapper.findAll('[aria-label="Health"] > div').find((item) => item.get('p').text() === label);
  return card?.get('h3').text();
}

/** The failed read that says `words`, with its Retry. */
function failureOf(wrapper: VueWrapper, words: string) {
  const failure = wrapper.findAllComponents(ReadFailure).find((item) => item.text().includes(words));
  if (!failure) throw new Error(`No failed read says "${words}"`);
  return failure;
}

describe('Home while its reads are on their way', () => {
  it('shows no zero and no "fine" while the sources and runs load', async () => {
    const { wrapper } = await mountHome({
      overviewState: 'loading',
      runState: 'loading',
      subscriptionState: 'loading',
    });
    for (const label of [
      'Collections running',
      'Failed collections',
      'Sources needing attention',
      'Active subscriptions',
    ])
      expect(valueOf(wrapper, label)).toBe('—');
    expect(wrapper.get('[aria-label="Health"]').text()).toContain('Loading…');
    expect(wrapper.text()).toContain('Loading collections…');
    expect(wrapper.text()).toContain('Loading sources…');
    expect(wrapper.text()).not.toContain('Every source is fine');
    expect(wrapper.text()).not.toContain('No collections yet');
  });

  it('waits for the runs once the sources arrived', async () => {
    const { wrapper } = await mountHome({ runState: 'loading' });
    expect(valueOf(wrapper, 'Failed collections')).toBe('—');
    expect(valueOf(wrapper, 'Sources needing attention')).toBe('0');
    expect(wrapper.text()).toContain('Loading collections…');
  });
});

describe('Home after a failed read', () => {
  it('says the source list could not load, with a Retry, and shows no figure as zero', async () => {
    const { wrapper } = await mountHome({
      overviewState: 'unavailable',
      runState: 'loading',
      subscriptionState: 'loading',
    });
    const failed = failureOf(wrapper, 'The sources could not be loaded.');
    await failed.get('button').trigger('click');
    expect(session.refresh).toHaveBeenCalledTimes(1);
    expect(valueOf(wrapper, 'Sources needing attention')).toBe('—');
    expect(valueOf(wrapper, 'Failed collections')).toBe('—');
    expect(wrapper.get('[aria-label="Health"]').text()).toContain('Could not load');
    expect(wrapper.text()).not.toContain('Every source is fine');
    expect(wrapper.text()).not.toContain('Sources appear here once they are registered.');
  });

  it('says the collections could not load when their sections could not, never "No collections yet"', async () => {
    const { wrapper } = await mountHome({ pipelineState: 'unavailable' });
    expect(valueOf(wrapper, 'Collections running')).toBe('—');
    expect(valueOf(wrapper, 'Failed collections')).toBe('—');
    expect(wrapper.text()).not.toContain('No collections yet');
    await failureOf(wrapper, 'The collections could not be loaded.').get('button').trigger('click');
    expect(session.refresh).toHaveBeenCalledTimes(1);
  });

  it('keeps the last figures after a failed refresh and says they are the last ones', async () => {
    const { wrapper } = await mountHome({ overviewState: 'stale', overviews: [troubled] });
    failureOf(wrapper, 'The sources could not be refreshed. This is the last good read.');
    expect(valueOf(wrapper, 'Sources needing attention')).toBe('1');
  });

  it('offers a Retry when only the runs could not be read', async () => {
    const { wrapper } = await mountHome({ runState: 'unavailable' });
    expect(valueOf(wrapper, 'Collections running')).toBe('—');
    const failed = failureOf(wrapper, 'The collections could not be loaded.');
    await failed.get('button').trigger('click');
    expect(session.refresh).toHaveBeenCalledTimes(1);
    expect(wrapper.text()).not.toContain('No collections yet');
  });

  it('says every source is fine only after the sources were read', async () => {
    const { wrapper } = await mountHome({ overviews: [{ ...troubled, status: 'healthy' }] });
    expect(wrapper.text()).toContain('Every source is fine.');
    expect(wrapper.text()).toContain('No collections yet.');
  });
});

describe('Home rows', () => {
  it('says why a source needs attention: its last run, a reading pause and its failures in a row', async () => {
    const { wrapper } = await mountHome({ overviews: [troubled] });
    const row = wrapper.get('[aria-label="Sources needing attention"] [data-attention-source="afisha"]');
    expect(row.get('a').text()).toBe('Afisha.uz');
    const last = row.get('[data-pill="last-collection"]');
    expect(last.attributes('data-variant')).toBe('danger');
    // A failed last collection opens its run.
    expect(row.find('a[href="/sources/afisha/runs/run-failed"]').exists()).toBe(true);
    expect(row.get('[data-attention-reason="paused"]').text()).toBe('reading paused · rate limited');
    expect(row.get('[data-attention-reason="failures"]').text()).toBe('3 failures in a row');
    expect(row.text()).not.toContain('needs attention');
  });

  it('counts nothing of a source this host has not loaded as running or needing attention', async () => {
    const { wrapper } = await mountHome({
      overviews: [{ ...troubled, isAvailable: false }],
      runs: [runOf('run-left', 'queued')],
    });
    expect(valueOf(wrapper, 'Collections running')).toBe('0');
    expect(valueOf(wrapper, 'Sources needing attention')).toBe('0');
    expect(wrapper.find('[data-attention-source]').exists()).toBe(false);
    expect(wrapper.text()).toContain('Every available source is fine.');
  });

  it('reads a queued run of a source this host has not loaded as not available, never as waiting', async () => {
    const { wrapper } = await mountHome({
      overviews: [{ ...troubled, isAvailable: false }],
      runs: [runOf('run-left', 'queued')],
    });
    const left = wrapper.get('[data-run="run-left"]');
    expect(left.text()).toContain('not available');
    expect(left.text()).not.toContain('waiting to start');
  });

  it('names a source that cannot be read', async () => {
    const { wrapper } = await mountHome({
      overviews: [
        {
          ...troubled,
          contentSourceStatus: 'retired',
          health: { hostKey: 'a', minDelayMs: 1, consecutiveFailures: 0 },
        },
      ],
    });
    const row = wrapper.get('[data-attention-source="afisha"]');
    expect(row.get('[data-attention-reason="state"]').text()).toBe('retired');
    expect(row.find('[data-attention-reason="failures"]').exists()).toBe(false);
  });

  it('tones each latest collection by how it ended, links its run and counts what it read', async () => {
    const { wrapper, go } = await mountHome({
      runs: [runOf('run-1', 'failed', { failed: 2 }), runOf('run-2', 'completed'), runOf('run-3', 'queued')],
    });
    const rows = wrapper.findAll('[aria-label="Latest collections"] li');
    expect(rows.map((row) => row.get('[data-variant]').attributes('data-variant'))).toEqual([
      'danger',
      'success',
      'info',
    ]);
    expect(rows[0]!.text()).toContain('5 pages · 23 found · 2 failed');
    expect(rows[2]!.text()).toContain('waiting to start');
    await rows[0]!.get('a').trigger('click');
    expect(go).toHaveBeenCalledWith({ kind: 'source', id: 'afisha', run: 'run-1' });
  });

  it('says the subscriptions could not be read, with a Retry that stays on Home, instead of 0', async () => {
    const { wrapper, go } = await mountHome({ subscriptionState: 'unavailable' });
    expect(valueOf(wrapper, 'Active subscriptions')).toBe('—');
    expect(wrapper.get('[aria-label="Health"]').text()).toContain('Could not load');
    const failed = failureOf(wrapper, 'The subscriptions could not be loaded.');
    await failed.get('button').trigger('click');
    expect(session.refresh).toHaveBeenCalledTimes(1);
    expect(go).not.toHaveBeenCalled();
  });

  it('keeps the last subscriptions count after a failed read and says so', async () => {
    const subscription = {
      id: 's1',
      tenantId: 't',
      pipelineId: 'fashion',
      modeType: 'pull' as const,
      backfillModeType: 'none' as const,
      status: 'active' as const,
    };
    const { wrapper } = await mountHome({
      subscriptionState: 'stale',
      subscriptions: [{ ...subscription, type: 'channel', rules: [], context: {}, createdAtUtc: '' }],
    });
    expect(valueOf(wrapper, 'Active subscriptions')).toBe('1');
    expect(wrapper.get('[aria-label="Health"]').text()).toContain('Following 1 section');
    const failed = failureOf(wrapper, 'The subscriptions could not be refreshed. This is the last good read.');
    expect(failed.find('button').exists()).toBe(true);
  });

  it('counts the active subscriptions in place of the delivery lag and opens Subscribers', async () => {
    const subscription = (id: string, state: string) =>
      ({
        id,
        tenantId: 't',
        pipelineId: 'fashion',
        modeType: 'pull',
        backfillModeType: 'none',
        status: state,
        context: {},
        createdAtUtc: '',
      }) as SubscriptionModel;
    const { wrapper, go } = await mountHome({
      subscriptions: [subscription('s1', 'active'), subscription('s2', 'active'), subscription('s3', 'paused')],
    });
    const health = wrapper.get('[aria-label="Health"]');
    expect(health.text()).not.toContain('Delivery lag');
    expect(valueOf(wrapper, 'Active subscriptions')).toBe('2');
    expect(health.text()).toContain('Following 1 section');
    const link = health.get('a[href="/subscribers"]');
    expect(link.text()).toBe('Active subscriptions');
    await link.trigger('click');
    expect(go).toHaveBeenCalledWith({ kind: 'subscribers' });
  });

  it('counts tag and selector subscriptions as active, naming them apart from the sections', async () => {
    const subscription = (id: string, extra: Partial<SubscriptionModel>): SubscriptionModel => ({
      id,
      tenantId: 't',
      type: 'channel',
      rules: [],
      modeType: 'pull',
      backfillModeType: 'none',
      status: 'active',
      context: {},
      createdAtUtc: '',
      ...extra,
    });
    const { wrapper } = await mountHome({
      subscriptions: [
        subscription('s1', { pipelineId: 'fashion' }),
        subscription('s2', { type: 'tag', rules: ['music'] }),
        subscription('s3', { type: 'selector', name: 'Fairs' }),
      ],
    });
    expect(valueOf(wrapper, 'Active subscriptions')).toBe('3');
    expect(wrapper.get('[aria-label="Health"]').text()).toContain('Following 1 section and 2 selections');
  });
});
