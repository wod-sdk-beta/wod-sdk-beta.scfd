import { describe, expect, it } from 'vitest';
import type { DiscoveryStatus, PipelineDiscoveryModel } from '@wod-sdk-beta/fe-scfd/contracts';
import { createDemoScfdClient } from '../src/integration/demo/CreateDemoScfdClient';

/** The page the console asks for (discoveries). */
const PageSize = 50;

/** Opens the demo and returns its discoveries read, the section that holds some and one that holds none. */
async function demo() {
  const stages = createDemoScfdClient().pipelineStages!;
  const pipelines = await createDemoScfdClient().listPipelines();
  if (!pipelines.ok) throw new Error('Demo pipelines missing');
  const idOf = (name: string) => pipelines.value.find((pipeline) => pipeline.name?.endsWith(name))!.id;
  return { stages, concerts: idOf('· Concerts'), calendar: idOf('· Calendar') };
}

/** Reads a section's discoveries page by page until the last one. */
async function pagesOf(
  { stages, concerts }: Awaited<ReturnType<typeof demo>>,
  limit: number,
  status?: DiscoveryStatus,
) {
  const pages: (readonly PipelineDiscoveryModel[])[] = [];
  let cursor: string | undefined;
  for (let isMore = true; isMore;) {
    const page = await stages.discoveries(concerts, cursor, limit, status);
    if (!page.ok) throw new Error('Demo discoveries page missing');
    pages.push(page.value.data);
    cursor = page.value.next;
    isMore = page.value.hasMore;
  }
  return pages;
}

describe('demo discoveries', () => {
  it('fill three pages of the console by their cursors, without a skip or a repeat', async () => {
    const pages = await pagesOf(await demo(), PageSize);

    expect(pages.map((page) => page.length)).toEqual([50, 50, 20]);
    expect(new Set(pages.flat().map((row) => row.id)).size).toBe(120);
    expect(new Set(pages.flat().map((row) => row.status))).toEqual(new Set(['pending', 'captured', 'failed', 'gone']));
    expect(pages.flat().map((row) => row.publishedAtUtc)).toEqual(
      pages
        .flat()
        .map((row) => row.publishedAtUtc)
        .sort()
        .reverse(),
    );
  });

  it('keep one status across pages, as many as the stage counts', async () => {
    const open = await demo();
    const stage = await open.stages.list(open.concerts);
    if (!stage.ok) throw new Error('Demo stages missing');
    const counts = stage.value.find((row) => row.type === 'postFollowUpCapture')!;

    const pending = await pagesOf(open, 4, 'pending');
    const failed = await pagesOf(open, 4, 'failed');

    expect(pending.map((page) => page.length)).toEqual([4, 4, 2]);
    expect(pending.flat().every((row) => row.status === 'pending')).toBe(true);
    expect([pending.flat().length, failed.flat().length]).toEqual([counts.pending, counts.failed]);
  });

  it('answer another section with none, and refuse its cursor, a made-up one and an oversized page', async () => {
    const { stages, concerts, calendar } = await demo();
    const first = await stages.discoveries(concerts, undefined, PageSize);
    if (!first.ok) throw new Error('Demo discoveries page missing');
    const none = await stages.discoveries(calendar, undefined, PageSize);

    expect(none.ok && none.value).toMatchObject({ data: [], hasMore: false });
    for (const refused of [
      await stages.discoveries(calendar, first.value.next, PageSize),
      await stages.discoveries(concerts, 'not-a-cursor', PageSize),
      await stages.discoveries(concerts, undefined, 201),
    ])
      expect(!refused.ok && refused.failure.status).toBe(400);
  });
});
