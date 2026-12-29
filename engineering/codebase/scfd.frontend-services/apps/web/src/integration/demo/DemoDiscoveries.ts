import { DiscoveryStatus, type PipelineDiscoveryModel } from '@wod-sdk-beta/fe-scfd/contracts';
import { pageTokenOf, readPageToken } from './DemoPageToken';
import { demoFieldProblem, demoProblem, type DemoFieldError } from './DemoProblem';
import type { DemoSay } from './DemoTexts';

/** The discoveries of the demo's section: three pages of the console's list (discoveries). @internal */
const DiscoveryCount = 120;

/** The newest discoveries still waiting for their details capture (discoveries). @internal */
const PendingCount = 10;

/** The positions whose details capture failed. @internal */
const FailedPositions: readonly number[] = [12, 60];

/** One discovery in this many left its site before the capture (discoveries). @internal */
const GoneEvery = 17;

/** The age of the newest discovery, and the gap to each older one (minutes). @internal */
const NewestAge = 80;
/** @internal */
const DiscoveryGap = 180;

/** The largest page the service answers, and the page when a query names no size (discoveries). @internal */
const MaxPageSize = 200;
/** @internal */
const DefaultPageSize = 50;

/** The programmes the synthetic concerts take turns with. @internal */
const Programmes = ['Chamber evening', 'Jazz quartet', 'Organ recital', 'Folk ensemble', 'Symphony night', 'Piano duo'];

/** Where the discovery at a position stands: the newest wait, a few failed or left, the rest are captured. @internal */
function statusAt(position: number): DiscoveryStatus {
  if (position < PendingCount) return DiscoveryStatus.Pending;
  if (FailedPositions.includes(position)) return DiscoveryStatus.Failed;
  return position % GoneEvery === 0 ? DiscoveryStatus.Gone : DiscoveryStatus.Captured;
}

/** Builds a section's synthetic discoveries, the newest found first. */
export function demoDiscoveries(
  catalogUrl: string,
  idOf: (position: number) => string,
  ago: (minutes: number) => string,
): readonly PipelineDiscoveryModel[] {
  return Array.from({ length: DiscoveryCount }, (_, position) => {
    const number = DiscoveryCount - position;
    const age = NewestAge + position * DiscoveryGap;
    return {
      id: idOf(position),
      externalKey: `concert-${number}`,
      url: `${catalogUrl}/concert-${number}`,
      title: `${Programmes[position % Programmes.length]} no. ${number}`,
      publishedAtUtc: ago(age + DiscoveryGap),
      lastSeenAtUtc: ago(NewestAge),
      catalogUrl,
      status: statusAt(position),
      nextDetailAtUtc: ago(position < PendingCount ? 0 : age),
    };
  });
}

/** Pages a section's discoveries as `GET api/pipelines/{id}/discoveries` does. */
export function demoDiscoveriesPage(
  say: DemoSay,
  pipelineId: string,
  discoveries: readonly PipelineDiscoveryModel[],
  params: URLSearchParams,
): Response {
  const status = params.get('status');
  const limit = Number(params.get('limit') ?? DefaultPageSize);
  const errors: DemoFieldError[] = [];
  if (status !== null && !Object.values<string>(DiscoveryStatus).includes(status))
    errors.push({ property: 'status', key: 'discoveries.status_unknown' });
  if (!Number.isInteger(limit) || limit < 1 || limit > MaxPageSize)
    errors.push({
      property: 'limit',
      key: 'request.limit_out_of_range',
      params: { From: 1, To: MaxPageSize },
    });
  if (errors.length) return demoFieldProblem(say, errors);
  const cursor = params.get('cursor') ?? '';
  const [owner, lastId] = (cursor && readPageToken(cursor, 2)) || [];
  const position = discoveries.findIndex((row) => row.id === lastId);
  if (cursor && (owner !== pipelineId || position < 0)) return demoProblem(say, 400, 'discoveries.cursor_invalid');
  const waiting = discoveries.slice(position + 1).filter((row) => status === null || row.status === status);
  const rows = waiting.slice(0, limit);
  const last = rows.at(-1);
  return Response.json({
    data: {
      data: rows,
      next: last ? pageTokenOf([pipelineId, last.id]) : cursor,
      hasMore: waiting.length > limit,
    },
  });
}
