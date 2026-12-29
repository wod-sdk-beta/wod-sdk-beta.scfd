import { afterEach, describe, expect, it, vi } from 'vitest';
import { demoClient, sayInEnglish } from './DemoClient';
import { demoRerunStatus } from '../src/integration/demo/DemoAiData';
import { RunReasonType, type RunChangedMessage } from '@wod-sdk-beta/fe-scfd/contracts';

afterEach(() => vi.useRealTimers());

describe('standalone demo client', () => {
  it('edits sections, runs collections and pulls delivery without calling a backend or real source', async () => {
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
    const network = vi.spyOn(globalThis, 'fetch').mockRejectedValue(new Error('No network in demo'));
    const api = demoClient();
    const pipelines = await api.listPipelines();
    if (!pipelines.ok) throw new Error('Demo pipelines missing');
    const original = pipelines.value[0]!;
    const metadata = await api.getContentSourceCapabilities(original.contentSourceId);
    expect(metadata.ok && metadata.value.configuration.readinessType).toBe('ready');
    const saved = await api.updatePipeline(original.id, {
      name: 'Edited synthetic section',
      scope: original.scope,
      schedules: [],
      limits: { maxPages: 9 },
    });
    expect(saved.ok && saved.value.name).toBe('Edited synthetic section');
    expect(saved.ok && saved.value.limits['maxPages']).toBe(9);
    const started = await api.startRun(original.id);
    expect(started.ok && started.value.status).toBe('queued');
    await vi.advanceTimersByTimeAsync(2000);
    const running = await api.listRuns([original.id]);
    expect(running.ok && running.value[0]?.status).toBe('running');
    await vi.advanceTimersByTimeAsync(2000);
    const completed = await api.listRuns([original.id]);
    expect(completed.ok && completed.value[0]?.status).toBe('completed');
    const subscriptions = await api.listSubscriptions();
    if (!subscriptions.ok) throw new Error('Demo subscription missing');
    const first = await api.pull(subscriptions.value[0]!.id);
    if (!first.ok) throw new Error('Demo delivery missing');
    expect(first.value.data.length).toBeGreaterThan(0);
    const next = await api.pull(subscriptions.value[0]!.id, first.value.next);
    expect(next.ok && next.value.data).toEqual([]);
    expect(network).not.toHaveBeenCalled();
    network.mockRestore();
  });

  it('tells its run feed of each step of a started run, and of a stop', async () => {
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
    const api = demoClient();
    const pipelines = await api.listPipelines();
    if (!pipelines.ok) throw new Error('Demo pipelines missing');
    const { id: pipelineId, contentSourceId } = pipelines.value[0]!;
    const heard: RunChangedMessage[] = [];
    const connections: boolean[] = [];
    const unsubscribe = api.runFeed!.subscribe({
      onRunChanged: (message) => heard.push(message),
      onResync: vi.fn(),
      onConnectionChanged: (isConnected) => connections.push(isConnected),
    });

    const ended = await api.startRun(pipelineId);
    await vi.advanceTimersByTimeAsync(4000);
    const stopped = await api.startRun(pipelineId);
    if (!ended.ok || !stopped.ok) throw new Error('Demo run did not start');
    await api.cancelRun(stopped.value.id);
    await vi.advanceTimersByTimeAsync(4000);

    expect(connections).toEqual([true]);
    expect(heard.map((message) => [message.runId, message.status])).toEqual([
      [ended.value.id, 'queued'],
      [ended.value.id, 'running'],
      [ended.value.id, 'completed'],
      [stopped.value.id, 'queued'],
      [stopped.value.id, 'cancelled'],
    ]);
    expect(heard[0]).toMatchObject({ pipelineId, contentSourceId });
    unsubscribe();
    await api.startRun(pipelineId);
    expect(heard).toHaveLength(5);
  });

  it('keeps one delivery log per subscription, each event as its declared schema', async () => {
    const api = demoClient();
    const subscriptions = await api.listSubscriptions();
    if (!subscriptions.ok) throw new Error('Demo subscriptions missing');
    let delivered = 0;
    for (const { id, schema, pipelineId } of subscriptions.value) {
      const page = await api.pull(id);
      if (!page.ok) throw new Error('Demo delivery missing');
      delivered += page.value.data.length;
      for (const event of page.value.data) {
        expect(event).toMatchObject({ subscriptionId: id, itemId: expect.any(String) });
        expect(event.pipelineId).toBe(pipelineId);
        expect(event.data).toMatchObject({ schema, postId: event.postId, revision: event.revision });
        expect(event.data).not.toHaveProperty('base');
      }
    }
    expect(delivered).toBeGreaterThan(0);
  });

  it('shows a subscriber that keeps up, one that stopped reading and one that never read', async () => {
    const api = demoClient();
    const listed = await api.listSubscriptions();
    if (!listed.ok) throw new Error('Demo subscriptions missing');
    const [current, behind, never] = listed.value;
    expect(current).toMatchObject({ lastReadAtUtc: expect.any(String), pending: 0, hasMorePending: false });
    expect(current).not.toHaveProperty('oldestPendingAtUtc');
    expect(behind).toMatchObject({ lastReadAtUtc: expect.any(String), oldestPendingAtUtc: expect.any(String) });
    expect(behind!.pending).toBeGreaterThan(0);
    expect(never).not.toHaveProperty('lastReadAtUtc');
    // The demo's reader is an operator, whose own look marks nothing.
    await api.pull(behind!.id);
    expect(await api.listSubscriptions()).toMatchObject({ value: [current, behind, never] });
  });

  it('refuses the cursor of another subscription, and a malformed one', async () => {
    const api = demoClient();
    const subscriptions = await api.listSubscriptions();
    if (!subscriptions.ok) throw new Error('Demo subscriptions missing');
    const [first, second] = subscriptions.value.map((subscription) => subscription.id);
    const own = await api.pull(first!);
    if (!own.ok) throw new Error('Demo delivery missing');

    const foreign = await api.pull(second!, own.value.next);
    const malformed = await api.pull(first!, 'no cursor');

    expect(!foreign.ok && foreign.failure.status).toBe(400);
    expect(!malformed.ok && malformed.failure.status).toBe(400);
  });

  it('reads the newest runs of named pipelines or of all, and misses an unknown one', async () => {
    const api = demoClient();
    const all = await api.listRuns([]);
    const pipelines = await api.listPipelines();
    if (!all.ok || !pipelines.ok) throw new Error('Demo runs missing');
    const counts = pipelines.value.map((pipeline) => all.value.filter((run) => run.pipelineId === pipeline.id).length);
    // The calendar has run more than 50 times: it keeps 50 of them, and every other section keeps its own.
    expect(Math.max(...counts)).toBe(50);
    expect(Math.min(...counts)).toBeGreaterThan(0);
    expect(all.value).toEqual([...all.value].sort((a, b) => b.queuedAtUtc.localeCompare(a.queuedAtUtc)));

    const [first, second] = pipelines.value.map((pipeline) => pipeline.id);
    const named = await api.listRuns([first!, second!]);
    expect(named.ok && named.value.map((run) => run.id)).toEqual(
      all.value.filter((run) => run.pipelineId === first || run.pipelineId === second).map((run) => run.id),
    );
    const unknown = await api.listRuns([first!, 'no-such-pipeline']);
    expect(!unknown.ok && unknown.failure.status).toBe(404);
  });

  it('serves the Sources area: twelve sources in seven publishers, Afisha.uz collected, its posts and revisions', async () => {
    const api = demoClient();
    const overview = await api.listContentSourceOverview();
    if (!overview.ok) throw new Error('Demo overview missing');
    expect(overview.value).toHaveLength(12);
    const afisha = overview.value[0]!;
    expect(afisha).toMatchObject({
      name: 'Afisha.uz',
      status: 'healthy',
      lastPostFollowUpCapture: { status: 'partial', newPosts: 4 },
    });
    expect(afisha.newPostsDaily).toHaveLength(14);
    expect(afisha.sections.filter((section) => section.isCollecting)).toHaveLength(2);
    // Afisha.uz, olx.uz's rentals, and the unloaded Craft fair site from before its package went.
    expect(overview.value.filter((source) => !source.lastPostFollowUpCapture)).toHaveLength(9);
    const publishers = await api.listContentPublishers();
    expect(publishers.ok && publishers.value.map((publisher) => publisher.name)).toContain('Teplo');
    const posts = await api.listContentSourcePosts(afisha.contentSourceId);
    if (!posts.ok) throw new Error('Demo posts missing');
    expect(posts.value).toHaveLength(15);
    // News, listing and gone posts give every general filter and the Deleted sort something to show.
    expect(new Set(posts.value.map((post) => post.type))).toEqual(new Set(['event', 'news', 'listing']));
    expect(posts.value.filter((post) => post.status === 'gone')).toHaveLength(3);
    expect(posts.value.filter((row) => row.imageUrl)).toHaveLength(7);
    expect(posts.value.slice(0, 2)).toMatchObject([
      { type: 'event', startsAt: '2025-11-18', endsAt: '2025-11-18', postedAt: '2025-11-01' },
      { type: 'event', startsAt: '2026-03-05', endsAt: '2027-06-10', postedAt: '2026-07-21' },
    ]);
    const fashionShow = posts.value.find((row) => row.title === 'Показ мод The Fashion Show Line 2026')!;
    expect(fashionShow.imageUrl).toMatch(/^data:image\/svg\+xml/);
    const show = await api.getPost(fashionShow.postId);
    expect(show.ok && show.value.base.media?.filter((item) => item.type === 'image')).toHaveLength(3);
    const revisions = await api.listPostRevisions(fashionShow.postId);
    expect(revisions.ok && revisions.value.map((row) => row.updatedFields)).toEqual([['location'], ['created']]);
    const reading = await api.setContentSourceReading(afisha.contentSourceId, { minDelayMs: 10000 });
    expect(reading.ok && reading.value.minDelayMs).toBe(10000);
  });

  it('names a host’s pause only while it lasts, and counts failed runs among the stage runs of a day', async () => {
    vi.useFakeTimers({ toFake: ['Date'] });
    const api = demoClient();
    const read = async () => {
      const overview = await api.listContentSourceOverview!();
      if (!overview.ok) throw new Error('Demo overview missing');
      return overview.value;
    };
    const paused = (await read()).filter((source) => source.health.pausedUntil);
    expect(paused.map((source) => source.key)).toEqual(['anons_uz']);
    vi.setSystemTime(Date.parse(paused[0]!.health.pausedUntil!));
    const { health } = (await read()).find((source) => source.key === 'anons_uz')!;
    expect([health.pausedUntil, health.pauseReasonType]).toEqual([undefined, undefined]);

    for (const source of await read()) {
      const summary = await api.getContentSourceSummary!(source.contentSourceId);
      if (!summary.ok) throw new Error('Demo summary missing');
      for (const day of summary.value.days) {
        const stageRuns = Object.values(day.runs).reduce((sum, count) => sum + count, 0);
        expect(day.failed, `${source.key} ${day.day}`).toBeLessThanOrEqual(stageRuns);
      }
    }
  });

  it('lists the seeded publishers as declared and never saved again', async () => {
    const api = demoClient();
    const list = async () => {
      const result = await api.listContentPublishers();
      if (!result.ok) throw new Error('Demo publishers missing');
      return result.value;
    };
    const seeded = await list();
    const afisha = seeded.find((publisher) => publisher.key === 'afisha')!;
    expect(afisha).toMatchObject({ name: 'Afisha' });
    expect(afisha).not.toHaveProperty('isRegistered');
    expect(afisha.updatedAt).toBe(afisha.createdAt);
  });

  it('keeps one source it has not loaded: old posts and runs stay readable, nothing runs, and a run answers 409', async () => {
    const api = demoClient();
    const overview = await api.listContentSourceOverview();
    if (!overview.ok) throw new Error('Demo overview missing');
    const unloaded = overview.value.filter((source) => !source.isAvailable);
    expect(unloaded.map((source) => source.name)).toEqual(['Craft fair site']);
    const source = unloaded[0]!;
    expect(source.nextPostFollowUpCaptureAt).toBeUndefined();
    expect(source.lastSuccessfulPostFollowUpCapture?.newPosts).toBe(2);
    expect(source.sections).toHaveLength(1);
    expect(source.sections[0]).toMatchObject({ isCollecting: false, isPaused: false, posts: 2 });
    expect(source.sections[0]!.nextDueAt).toBeUndefined();
    expect(source.sections[0]!.postFollowUpCaptureType).toBeUndefined();

    const posts = await api.listContentSourcePosts(source.contentSourceId);
    expect(posts.ok && posts.value).toHaveLength(2);
    const history = await api.listContentSourceRuns!(source.contentSourceId, {});
    expect(history.ok && history.value.items.map((run) => run.status)).toEqual(['completed', 'completed']);
    const metadata = await api.getContentSourceCapabilities(source.contentSourceId);
    expect(metadata.ok && metadata.value.workTypes).toEqual([]);
    expect(metadata.ok && metadata.value.configuration.readinessType).toBe('unavailable');

    const pipelineId = source.sections[0]!.pipelineId;
    const stages = await api.pipelineStages!.list(pipelineId);
    expect(stages.ok && stages.value.map((stage) => stage.isAvailable)).toEqual([false, false, false]);
    expect(stages.ok && stages.value[0]!.schedule).toMatchObject({ every: 'PT6H', isEnabled: true });
    const refused = await api.startRun(pipelineId, 'postPreviewCapture');
    expect(!refused.ok && [refused.failure.status, refused.failure.problem?.['detail']]).toEqual([
      409,
      'This host has not loaded the package of the source.',
    ]);
  });

  it('registers a subscriber only under a slug the service accepts', async () => {
    const api = demoClient();
    const named = await api.registerTenant({ slug: 'Ocharo Events', name: 'Ocharo Events' });
    expect(!named.ok && named.failure.status).toBe(400);
    const slugged = await api.registerTenant({ slug: 'ocharo-events', name: 'Ocharo Events' });
    expect(slugged.ok && slugged.value.slug).toBe('ocharo-events');
  });

  it('refuses an equal subscription in the service’s words, and accepts one that receives something else', async () => {
    const api = demoClient();
    const seeded = await api.listSubscriptions();
    if (!seeded.ok) throw new Error('Demo subscriptions missing');
    const { tenantId, pipelineId } = seeded.value[0]!;
    const equal = { tenantId, pipelineId: pipelineId!, schema: 'wod.event.v1' };
    const answer = async (body: Parameters<typeof api.subscribe>[0]) => {
      const result = await api.subscribe(body);
      return result.ok ? 'created' : [result.failure.status, result.failure.problem?.['detail']];
    };
    const held = [409, 'The tenant already has this subscription: the same pipeline, schema, filter and context.'];
    expect(await answer(equal)).toEqual(held);

    const second = await api.registerTenant({ slug: 'second', name: 'Second' });
    if (!second.ok) throw new Error('Demo tenant missing');
    const others: Parameters<typeof api.subscribe>[0][] = [
      { ...equal, tenantId: second.value.id },
      { tenantId, pipelineId: equal.pipelineId },
      { ...equal, filterKey: 'tag:music' },
      { ...equal, context: { search: 'flats' } },
      { ...equal, context: { search: 'houses' } },
      { ...equal, context: { search: 'flats', catalog: 'one' } },
    ];
    for (const other of others) {
      expect(await answer(other)).toBe('created');
      expect(await answer(other)).toEqual(held);
    }
    const listed = await api.listSubscriptions();
    expect(listed.ok && listed.value).toHaveLength(seeded.value.length + others.length);
  });

  it('refuses the schedules the service refuses, in its words', async () => {
    const api = demoClient();
    const pipelines = await api.listPipelines();
    if (!pipelines.ok) throw new Error('Demo pipelines missing');
    const { id, scope } = pipelines.value[0]!;
    const capture = { type: 'capture', isEnabled: true, timeZone: 'Asia/Tashkent' } as const;
    const save = async (schedules: Parameters<typeof api.updatePipeline>[1]['schedules']) => {
      const saved = await api.updatePipeline(id, { scope, schedules });
      return saved.ok ? 'saved' : saved.failure.problem?.['detail'];
    };
    expect(await save([{ ...capture, modeType: 'interval', every: 'PT6H', cron: '0 9 * * *' }])).toBe(
      'An interval schedule takes no cron expression.',
    );
    expect(await save([{ ...capture, modeType: 'interval', every: 'PT1M' }])).toBe(
      'An interval schedule runs every 5 minutes or more.',
    );
    expect(await save([{ ...capture, modeType: 'cron', cron: '0 9 * * *', every: 'PT6H' }])).toBe(
      'A cron schedule takes no interval.',
    );
    expect(await save([{ ...capture, modeType: 'cron', cron: 'daily' }])).toBe(
      'A cron schedule needs a five- or six-field cron expression.',
    );
    expect(await save([{ ...capture, modeType: 'adaptive', every: 'PT6H', maxEvery: 'PT1H' }])).toBe(
      'An adaptive schedule needs a longest interval at or above its shortest one.',
    );
    expect(
      await save([
        { ...capture, modeType: 'interval', every: 'PT6H' },
        { ...capture, type: 'postPreviewCapture', modeType: 'interval', every: 'PT6H' },
      ]),
    ).toBe('A section runs either capture or the Post Preview Capture and Post FollowUp Capture stages.');
    expect(await save([{ ...capture, modeType: 'cron', cron: '0 9 * * *' }])).toBe('saved');
  });

  it('shows a tag subscription, a calendar section cut off by a restart, and a listing a processor read', async () => {
    const api = demoClient();
    const subscriptions = await api.listSubscriptions();
    expect(subscriptions.ok && subscriptions.value.filter((row) => !row.pipelineId)).toMatchObject([
      { type: 'tag', rules: ['music', 'theatre'], status: 'active' },
    ]);

    const overview = await api.listContentSourceOverview();
    if (!overview.ok) throw new Error('Demo overview missing');
    const olx = overview.value.find((source) => source.name === 'olx.uz')!;
    expect(olx.lastPostFollowUpCapture?.status).toBe('interrupted');
    // The listing came yesterday: the source's daily counts hold it, as its activity does.
    expect(olx.newPostsDaily.reduce((total, count) => total + count, 0)).toBe(1);
    const [section] = olx.sections;
    expect(section).toMatchObject({ isCollecting: true, lastRun: { status: 'interrupted' } });
    expect(section).not.toHaveProperty('captureEvery');
    // 06:00 in Tashkent.
    expect(section!.nextDueAt).toMatch(/T01:00:00\.000Z$/);
    expect(Date.parse(section!.nextDueAt!)).toBeGreaterThan(Date.now());

    const posts = await api.listContentSourcePosts(olx.contentSourceId);
    if (!posts.ok) throw new Error('Demo posts missing');
    const processing = await api.listPostProcessing!(posts.value[0]!.postId);
    expect(processing.ok && processing.value.map((row) => row.processor)).toEqual([
      'rental-terms@2:anthropic/claude-haiku-5-5:prompt-3',
    ]);
    const stages = await api.pipelineStages!.list(section!.pipelineId);
    expect(stages.ok && stages.value.at(-1)!.processorKeys).toContain('rental-terms@2');
  });

  it('says when a gone post left its source', async () => {
    const api = demoClient();
    const overview = await api.listContentSourceOverview();
    if (!overview.ok) throw new Error('Demo overview missing');
    const page = await api.queryContentSourcePosts(overview.value[0]!.contentSourceId, {
      filters: { availability: ['gone'] },
      sortType: 'deleted',
    });
    if (!page.ok) throw new Error('Demo posts missing');
    const times = page.value.items.map((row) => row.goneAt);
    expect(times).toHaveLength(3);
    expect(times.every(Boolean)).toBe(true);
    expect(times).toEqual([...times].sort().reverse());
  });

  it('parks the post whose tags pass failed in its re-run status', async () => {
    const api = demoClient();
    const overview = await api.listContentSourceOverview();
    if (!overview.ok) throw new Error('Demo overview missing');
    const pages = await Promise.all(
      overview.value.map((source) => api.queryContentSourceProcessed!(source.contentSourceId, {})),
    );
    const posts = pages.flatMap((page) => (page.ok ? page.value.items : []));
    const failed = posts.filter((post) => post.tags.status === 'failed');

    const status = demoRerunStatus(sayInEnglish, posts);

    expect(failed).toHaveLength(1);
    expect(status.remaining['post-tags']).toMatchObject({
      retrying: 0,
      parked: 1,
      parkedPosts: [{ postId: failed[0]!.postId, failureCount: 12, reason: 'badRequest' }],
    });
    expect(status.isDone).toBe(false);
    expect(posts.filter((post) => post.tags.isParked)).toEqual(failed);
    const source = overview.value[pages.findIndex((page) => page.ok && page.value.items.includes(failed[0]!))]!;
    const details = await api.getContentSourceProcessedPost!(source.contentSourceId, failed[0]!.postId);
    expect(details.ok && details.value.passes[0]).toMatchObject({
      errorType: 'badRequest',
      isParked: true,
      failureCount: 12,
    });
  });

  it('fails only the reads it is asked to fail', async () => {
    const api = demoClient(['pipelines', 'overview']);
    const pipelines = await api.listPipelines();
    expect(!pipelines.ok && pipelines.failure.status).toBe(503);
    expect((await api.listContentSourceOverview()).ok).toBe(false);
    expect((await api.listContentSources()).ok).toBe(true);
    expect((await api.pipelineStages!.list('00000000-0000-4000-8000-000000000005')).ok).toBe(true);
  });

  it('serves the source catalog: twelve sources on seven turned-on entries, five new entries and one turned off', async () => {
    const api = demoClient();
    const read = async () => {
      const result = await api.listContentSourceCatalog();
      if (!result.ok) throw new Error('Demo catalog missing');
      return result.value;
    };
    const overview = async () => {
      const result = await api.listContentSourceOverview();
      if (!result.ok) throw new Error('Demo overview missing');
      return result.value;
    };

    const entries = await read();
    const ofState = (state: string) => entries.filter((entry) => entry.status === state);
    expect(ofState('on')).toHaveLength(7);
    expect(ofState('new')).toHaveLength(5);
    expect(ofState('off')).toHaveLength(1);
    expect(ofState('new').filter((entry) => entry.type === 'events')).toHaveLength(3);
    expect(ofState('new').filter((entry) => entry.type === 'listings')).toHaveLength(2);
    expect(ofState('new').every((entry) => entry.contentSources.length === 0 && entry.hosts.length > 0)).toBe(true);
    expect(ofState('on').flatMap((entry) => entry.contentSources)).toHaveLength(12);
    const off = ofState('off')[0]!;
    expect(off).toMatchObject({ key: 'ocharo.kultura', name: 'Kultura', catalog: 'ocharo' });
    expect(off.updatedAtUtc).toBeTruthy();

    const shown = await overview();
    expect(shown).toHaveLength(12);
    expect(shown.some((source) => source.contentSourceId === off.contentSources[0]!.contentSourceId)).toBe(false);
    expect(shown.find((source) => source.name === 'Afisha.uz')?.catalogKey).toBe('ocharo.afisha');
    const registered = await api.listContentSources();
    if (!registered.ok) throw new Error('Demo sources missing');
    expect(registered.value).toHaveLength(13);
    expect(registered.value.find((source) => source.id === off.contentSources[0]!.contentSourceId)).toMatchObject({
      catalogKey: 'ocharo.kultura',
      isTurnedOn: false,
    });
    expect(registered.value.filter((source) => source.isTurnedOn)).toHaveLength(12);

    const back = await api.setCatalogContentSourceTurnedOn(off.key, true);
    expect(back.ok && back.value.status).toBe('on');
    expect(await overview()).toHaveLength(13);

    const birbir = ofState('new').find((entry) => entry.key === 'marketplace.birbir_uz')!;
    const setUp = await api.setCatalogContentSourceTurnedOn(birbir.key, true);
    expect(setUp.ok && setUp.value.status).toBe('on');
    expect(setUp.ok && setUp.value.contentSources.map((source) => source.name)).toEqual(['birbir.uz']);
    const withSetUp = await overview();
    expect(withSetUp).toHaveLength(14);
    expect(withSetUp.find((source) => source.name === 'birbir.uz')?.catalogKey).toBe(birbir.key);

    const afisha = await api.setCatalogContentSourceTurnedOn('ocharo.afisha', false);
    expect(afisha.ok && afisha.value.status).toBe('off');
    expect(await overview()).toHaveLength(11);
    expect((await read()).filter((entry) => entry.status !== 'on')).toHaveLength(5);
    const missing = await api.setCatalogContentSourceTurnedOn('ocharo.unknown', true);
    expect(!missing.ok && missing.failure.status).toBe(404);
  });

  it('pages a source’s runs with tokens, newest first, filtered on the server and counted over its whole history', async () => {
    const api = demoClient();
    const overview = await api.listContentSourceOverview();
    if (!overview.ok) throw new Error('Demo overview missing');
    const afisha = overview.value[0]!.contentSourceId;
    const read = async (query: Parameters<NonNullable<typeof api.listContentSourceRuns>>[1]) => {
      const page = await api.listContentSourceRuns!(afisha, query);
      if (!page.ok) throw new Error('Demo source runs missing');
      return page.value;
    };

    const whole = await read({});
    expect(whole.items.length).toBeGreaterThan(2);
    expect(whole.items).toHaveLength(whole.totalCount);
    expect(whole.nextPageToken).toBeUndefined();
    const queued = whole.items.map((run) => run.queuedAtUtc);
    expect(queued).toEqual([...queued].sort().reverse());

    const walked: string[] = [];
    let token: string | undefined;
    do {
      const page = await read({ pageSize: 2, ...(token ? { pageToken: token } : {}) });
      expect(page.items.length).toBeLessThanOrEqual(2);
      expect(page.pageSize).toBe(2);
      expect(page.totalCount).toBe(whole.totalCount);
      walked.push(...page.items.map((run) => run.id));
      token = page.nextPageToken ?? undefined;
    } while (token);
    expect(walked).toEqual(whole.items.map((run) => run.id));
    expect((await read({ pageSize: 1000 })).pageSize).toBe(100);

    expect(whole.counts.all).toBe(whole.totalCount);
    expect(whole.counts.pipelines.reduce((sum, pipeline) => sum + pipeline.all, 0)).toBe(whole.counts.all);
    expect(whole.items.find((run) => run.completionReasonType === RunReasonType.PageLimit)?.isAttentionNeeded).toBe(
      false,
    );
    const attention = await read({ isAttentionNeeded: true });
    expect(attention.items.length).toBeGreaterThan(0);
    expect(attention.items.every((run) => run.isAttentionNeeded && run.status === 'failed')).toBe(true);
    expect(attention.totalCount).toBe(whole.counts.needsAttention);
    expect(attention.counts).toEqual(whole.counts);
    const section = whole.counts.pipelines[0]!;
    const own = await read({ pipelineId: section.pipelineId });
    expect(own.totalCount).toBe(section.all);
    expect(own.items.every((run) => run.pipelineId === section.pipelineId)).toBe(true);

    const altered = await api.listContentSourceRuns!(afisha, { pageToken: 'not-a-page-token' });
    expect(!altered.ok && altered.failure.status).toBe(400);
    const elsewhere = await api.listContentSourceRuns!('unknown-source', {});
    expect(!elsewhere.ok && elsewhere.failure.status).toBe(404);

    const started = await api.startRun(section.pipelineId);
    if (!started.ok) throw new Error('Demo run did not start');
    const head = await read({ pageSize: 1 });
    expect(head.items.map((run) => run.id)).toEqual([started.value.id]);
    expect(head.totalCount).toBe(whole.totalCount + 1);
    expect(head.nextPageToken).toBeTruthy();
  });

  it('keeps changes local to one demo instance and honours cancellation', async () => {
    const first = demoClient();
    const second = demoClient();
    const pipelines = await first.listPipelines();
    if (!pipelines.ok) throw new Error('Missing fixture');
    const pipeline = pipelines.value[0]!;
    await first.setPipelinePaused(pipeline.id, true);
    const untouched = await second.listPipelines();
    expect(untouched.ok && untouched.value[0]?.status).toBe('active');
    const controller = new AbortController();
    controller.abort();
    expect((await first.listContentSources(controller.signal)).ok).toBe(false);
  });

  it('serves the AI views: processed posts with their provenance, and subjects with their years, posts and calendar', async () => {
    const api = demoClient();
    const overview = await api.listContentSourceOverview();
    if (!overview.ok) throw new Error('Demo overview missing');
    const afisha = overview.value[0]!.contentSourceId;
    const processed = await api.queryContentSourceProcessed!(afisha, {});
    if (!processed.ok) throw new Error('Demo processed posts missing');
    expect(processed.value.total).toBeGreaterThan(3);
    expect(processed.value.items.some((post) => post.tags.answer.provider === 'openai')).toBe(true);
    expect(overview.value[0]!.processedCount).toBe(processed.value.total);
    expect(new Set(processed.value.items.map((post) => post.tags.answer.provider))).toEqual(
      new Set(['anthropic', 'openai', 'google']),
    );
    const flash = processed.value.items.find((post) => post.tags.answer.provider === 'google');
    expect(flash?.tags.answer).toMatchObject({ model: 'gemini-2.5-flash' });
    expect(typeof flash?.tags.answer.inputTokens).toBe('number');
    expect(typeof flash?.tags.answer.outputTokens).toBe('number');
    expect(processed.value.items.every((post) => !!post.status && !!post.type && !!post.pipelineId)).toBe(true);
    expect(new Set(processed.value.items.map((post) => post.language))).toEqual(new Set(['ru', 'en']));
    const show = processed.value.items.find((post) => post.title.startsWith('Показ мод'));
    expect(show).toMatchObject({ type: 'event', language: 'ru', postedAt: '2026-10-14T09:00:00Z' });
    expect(show?.imageUrl).toBeTruthy();
    const events = await api.queryContentSourceProcessed!(afisha, {
      filters: { type: ['event'] },
      sortType: 'collected',
    });
    if (!events.ok) throw new Error('Demo processed query failed');
    expect(events.value.items.length).toBeGreaterThan(0);
    expect(events.value.items.every((post) => post.type === 'event')).toBe(true);
    expect(events.value.matched).toBe(events.value.items.length);
    expect(events.value.total).toBe(processed.value.total);
    expect(events.value.facets.map((facet) => facet.key)).toEqual(['type', 'section', 'language', 'availability']);
    const paged = await api.queryContentSourceProcessed!(afisha, { limit: 2 });
    expect(paged.ok && paged.value.nextCursor).toBeTruthy();

    const opened = await api.getContentSourceProcessedPost!(afisha, show!.postId);
    if (!opened.ok) throw new Error('Demo processed post missing');
    expect(opened.value.post).toEqual(show);
    expect(opened.value.passes.map((pass) => pass.passType)).toEqual(['post-tags', 'extract-event']);
    expect(opened.value.passes.every((pass) => !!pass.inferenceId && typeof pass.answer.latencyMs === 'number')).toBe(
      true,
    );
    expect(opened.value.evidence.map((entry) => entry.field)).toEqual([
      'occurrences[0]',
      'prices[0]',
      'registration.deadline',
    ]);
    expect(opened.value.evidence.every((entry) => entry.quotes.length > 0)).toBe(true);
    const plain = processed.value.items.find((post) => !post.extraction)!;
    const bare = await api.getContentSourceProcessedPost!(afisha, plain.postId);
    expect(bare.ok && bare.value.evidence).toEqual([]);
    expect(bare.ok && bare.value.passes.map((pass) => pass.passType)).toEqual(['post-tags']);
    expect((await api.getContentSourceProcessedPost!(afisha, 'unknown-post')).ok).toBe(false);

    const subjects = api.subjects!;
    const found = await subjects.search({ q: 'fashion week' });
    if (!found.ok) throw new Error('Demo subjects missing');
    const week = found.value.data[0]!;
    expect(week).toMatchObject({ name: 'Tashkent Fashion Week', cadenceType: 'annual' });
    expect(week.years.some((year) => year.isPredicted)).toBe(true);
    const timeline = await subjects.get(week.id);
    expect(timeline.ok && timeline.value.years.length).toBeGreaterThan(2);
    const posts = await subjects.posts(week.id, { limit: 200 });
    expect(posts.ok && posts.value.data.map((post) => post.roleType)).toContain('update');
    const today = new Date();
    const next = new Date(today);
    next.setDate(next.getDate() + 365);
    const iso = (date: Date) => date.toISOString().slice(0, 10);
    const calendar = await subjects.calendar({ from: iso(today), to: iso(next) });
    expect(calendar.ok && calendar.value.some((entry) => entry.occurrence.isPredicted)).toBe(true);
  });

  it('pages its subjects past the first 100, and answers one page to a name', async () => {
    const subjects = demoClient().subjects!;
    const ids: string[] = [];
    let cursor: string | undefined;
    do {
      const page = await subjects.search({ limit: 100, ...(cursor ? { cursor } : {}) });
      if (!page.ok) throw new Error('Demo subjects missing');
      ids.push(...page.value.data.map((subject) => subject.id));
      cursor = page.value.hasMore ? page.value.next : undefined;
    } while (cursor);

    expect(ids.length).toBeGreaterThan(200);
    expect(new Set(ids).size).toBe(ids.length);
    const flats = await subjects.search({ q: 'flat', limit: 100 });
    expect(flats.ok && [flats.value.data.length, flats.value.hasMore, flats.value.next]).toEqual([100, false, '']);
  });

  it('has one flat whose posts are all gone, saying so on its row and its page alike', async () => {
    const subjects = demoClient().subjects!;
    const listed = await subjects.search({ limit: 100 });
    if (!listed.ok) throw new Error('Demo subjects missing');
    const gone = listed.value.data.filter((subject) => subject.goneAtUtc);
    expect(gone.map((subject) => subject.subjectType)).toEqual(['listing']);
    const page = await subjects.get(gone[0]!.id);
    expect(page.ok && page.value.goneAtUtc).toBe(gone[0]!.goneAtUtc);
  });

  it('holds a run that spans the New Year, and its posts, in both years', async () => {
    vi.useFakeTimers({ toFake: ['Date'] });
    // The demo's next Tashkent Fashion Week starts two days from now and lasts three.
    vi.setSystemTime(new Date('2026-12-29T09:00:00Z'));
    try {
      const subjects = demoClient().subjects!;
      const found = await subjects.search({ q: 'fashion week', year: 2027 });
      if (!found.ok) throw new Error('Demo subjects missing');
      const week = found.value.data[0]!;
      const timeline = await subjects.get(week.id);
      if (!timeline.ok) throw new Error('Demo subject missing');
      const runs = (year: number) => timeline.value.years.find((row) => row.year === year)!;
      const run = runs(2026).occurrences.find((row) => row.starts === '2026-12-31')!;
      const posts = async (year: number) => {
        const page = await subjects.posts(week.id, { year });
        return page.ok ? page.value.data.filter((post) => post.occurrenceId === run.id).length : -1;
      };

      expect(run.ends).toBe('2027-01-02');
      expect(runs(2027).occurrences.map((row) => row.id)).toContain(run.id);
      expect(await posts(2026)).toBeGreaterThan(0);
      expect(await posts(2027)).toBe(await posts(2026));
      expect(week.years.find((row) => row.year === 2027)!.posts).toBe(runs(2027).posts);
      expect(runs(2027).posts).toBe(await posts(2027));
    } finally {
      vi.useRealTimers();
    }
  });
});
