import { describe, expect, it } from 'vitest';
import type { RunModel } from '@wow-two-beta/fe-harvest/contracts';
import { createDemoHarvestClient } from '../src/integration/demo/CreateDemoHarvestClient';

/** Opens the demo and returns its client, Afisha.uz's source id and that source's pipelines. */
async function afisha() {
  const api = createDemoHarvestClient();
  const containers = await api.listContainers();
  if (!containers.ok) throw new Error('Demo container missing');
  const container = containers.value[0]!.id;
  const overview = await api.listSourceOverview(container);
  const pipelines = await api.listPipelines(container);
  if (!overview.ok || !pipelines.ok) throw new Error('Demo sources missing');
  const sourceId = overview.value.find((source) => source.name === 'Afisha.uz')!.sourceId;
  return { api, sourceId, pipelines: pipelines.value.filter((pipeline) => pipeline.sourceId === sourceId) };
}

describe('demo source runs', () => {
  it('pages every run of a source newest first with tokens, without a skip or a repeat', async () => {
    const { api, sourceId, pipelines } = await afisha();
    const read: RunModel[] = [];
    const tokens: (string | undefined)[] = [];
    let pageToken: string | undefined;
    do {
      const page = await api.listSourceRuns!(sourceId, { pageSize: 2, ...(pageToken ? { pageToken } : {}) });
      if (!page.ok) throw new Error('Demo runs page missing');
      expect(page.value.pageSize).toBe(2);
      expect(page.value.totalCount).toBe(5);
      expect(page.value.counts.all).toBe(5);
      expect(page.value.counts.needsAttention).toBe(1);
      expect(page.value.counts.pipelines.map((row) => row.pipelineId)).toEqual(
        pipelines.map((pipeline) => pipeline.id).sort(),
      );
      read.push(...page.value.items);
      pageToken = page.value.nextPageToken;
      tokens.push(pageToken);
    } while (pageToken && read.length <= 5);

    expect(read).toHaveLength(5);
    expect(new Set(read.map((run) => run.id)).size).toBe(5);
    expect(read.map((run) => run.queuedAtUtc)).toEqual(
      read
        .map((run) => run.queuedAtUtc)
        .sort()
        .reverse(),
    );
    expect(tokens.map((token) => typeof token)).toEqual(['string', 'string', 'undefined']);
  });

  it('filters by pipeline and attention on the route, keeping the whole-history counts', async () => {
    const { api, sourceId, pipelines } = await afisha();
    const fashion = pipelines[0]!.id;

    const attention = await api.listSourceRuns!(sourceId, { needsAttention: true });
    const others = await api.listSourceRuns!(sourceId, { needsAttention: false });
    const section = await api.listSourceRuns!(sourceId, { pipelineId: fashion });

    expect(attention.ok && attention.value.items.map((run) => [run.status, run.needsAttention])).toEqual([
      ['failed', true],
    ]);
    expect(others.ok && others.value.items.every((run) => run.needsAttention === false)).toBe(true);
    expect(others.ok && others.value.totalCount).toBe(4);
    expect(section.ok && section.value.items.every((run) => run.pipelineId === fashion)).toBe(true);
    expect(section.ok && section.value.totalCount).toBe(3);
    expect(section.ok && section.value.counts.all).toBe(5);
    expect(section.ok && section.value.nextPageToken).toBeUndefined();
  });

  it('refuses a token no page answered with and a source the demo does not hold', async () => {
    const { api, sourceId } = await afisha();

    expect((await api.listSourceRuns!(sourceId, { pageToken: 'not-a-token' })).ok).toBe(false);
    expect((await api.listSourceRuns!('00000000-0000-4000-8000-999999999999', {})).ok).toBe(false);
  });

  it('draws caex.uz’s days with a failed one and varied new posts, and lists a grid day’s runs by their finish', async () => {
    const api = createDemoHarvestClient();
    const caex = '00000000-0000-4000-8000-000000000210';
    const summary = await api.getSourceSummary!(caex);
    if (!summary.ok) throw new Error('Demo summary missing');
    const days = summary.value.days;
    expect(days.some((day) => day.failed > 0)).toBe(true);
    expect(new Set(days.map((day) => day.newPosts)).size).toBeGreaterThan(4);
    expect(days.some((day) => day.newPosts > 0 && Object.keys(day.runs).length === 0)).toBe(true);
    expect(days.map((day) => day.day)).toEqual(days.map((day) => day.day).sort());

    const failedDay = days.find((day) => day.failed > 0)!;
    const next = new Date(Date.parse(`${failedDay.day}T00:00:00Z`) + 86_400_000).toISOString().slice(0, 10);
    const page = await api.listSourceRuns!(caex, { from: `${failedDay.day}T00:00:00Z`, to: `${next}T00:00:00Z` });
    if (!page.ok) throw new Error('Demo day runs missing');
    const stageRuns = Object.values(failedDay.runs).reduce((sum, count) => sum + (count ?? 0), 0);
    expect(page.value.totalCount).toBe(stageRuns);
    expect(page.value.items.filter((run) => run.status === 'failed')).toHaveLength(failedDay.failed);
    expect(page.value.counts.all).toBeGreaterThan(page.value.totalCount);
    expect((await api.listSourceRuns!(caex, { from: `${next}T00:00:00Z`, to: `${failedDay.day}T00:00:00Z` })).ok).toBe(
      false,
    );
  });
});
