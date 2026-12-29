// @vitest-environment node
/// <reference types="vite/client" />
import type { ApiFailure } from '@wod-sdk-beta/fe/foundation/http';
import type { Result } from '@wod-sdk-beta/fe/foundation/results';
import ts from 'typescript';
import { describe, expect, it } from 'vitest';
import { createScfdClient, type ScfdClient } from '../src/kit';
import {
  ContentSourceAttentionType,
  ContentSourceAttentionSeverityLevel,
  AiErrorKind,
  AiOutcome,
  CaptureFlag,
  ContentSourceCollectionStatus,
  ContentSourceStatus,
  DiscoveryWalkType,
  FetchOutcomeType,
  PostSubjectType,
  RunReasonType,
  RunStatus,
  RunTriggerType,
  WorkType,
  type ContentSourceAttentionModel,
  type ContentSourceOverviewModel,
  type PipelineModel,
  type ProcessedAttemptModel,
  type RunModel,
} from '../src/contracts';
import { contentSourcePauseReason, contentSourceStateLabel } from '../src/admin/scfdConsole/ContentSourcePresentation';
import { attentionFact } from '../src/admin/scfdConsole/OverviewWords';
import { outcomeWords, statusWords } from '../src/admin/scfdConsole/RunWords';
import { RunReasonWords, stopReasonWords } from '../src/admin/scfdConsole/StopReasonWords';
import { WorkLabels } from '../src/admin/scfdConsole/PipelineActivity';
import { autoOffWords, scheduleWords, TriggerWords, walkWords } from '../src/admin/scfdConsole/PipelineSchedule';
import { errorKindWords, OutcomeWords } from '../src/admin/scfdConsole/ProcessingPassWords';
import { subjectTypeWords } from '../src/admin/scfdConsole/TagWords';

/** One recorded answer of the API; `ConsoleContractPagesTests` in the backend records and pins these pages. */
interface Page {
  readonly request: string;
  readonly response: { readonly data: unknown };
}

const Folder = './fixtures/api/';
const pages = Object.entries(import.meta.glob<Page>('./fixtures/api/*.json', { eager: true, import: 'default' })).map(
  ([file, page]) => ({ name: file.slice(Folder.length, -'.json'.length), ...page }),
);

type Read = (client: ScfdClient, ids: readonly string[]) => Promise<Result<unknown, ApiFailure>>;

/** Each read of the kit; the ids come from the recorded route in its order. */
const Reads: Readonly<Record<string, Read>> = {
  getContentSourceCapabilities: (client, [id]) => client.getContentSourceCapabilities(id!),
  getContentSourceImagePolicy: (client) => client.getContentSourceImagePolicy(),
  getContentSourceProcessedPost: (client, [source, post]) => client.getContentSourceProcessedPost(source!, post!),
  getContentSourceSummary: (client, [id]) => client.getContentSourceSummary(id!),
  getPost: (client, [id]) => client.getPost(id!),
  listContentPublishers: (client) => client.listContentPublishers(),
  listContentSourceCatalog: (client) => client.listContentSourceCatalog(),
  listContentSourceOverview: (client) => client.listContentSourceOverview(),
  listContentSourcePosts: (client, [id]) => client.listContentSourcePosts(id!),
  listContentSourceRuns: (client, [id]) => client.listContentSourceRuns(id!, {}),
  listContentSources: (client) => client.listContentSources(),
  listHosts: (client) => client.listHosts(),
  listPipelines: (client) => client.listPipelines(),
  listPostProcessing: (client, [id]) => client.listPostProcessing(id!),
  listPostRevisions: (client, [id]) => client.listPostRevisions(id!),
  listPosts: (client) => client.listPosts(),
  listRuns: (client) => client.listRuns(['pipeline']),
  listSubscriptions: (client) => client.listSubscriptions(),
  listTenants: (client) => client.listTenants(),
  'pipelineStages.audit': (client, [id]) => client.pipelineStages.audit(id!, 0, 50),
  'pipelineStages.discoveries': (client, [id]) => client.pipelineStages.discoveries(id!, undefined, 50),
  'pipelineStages.list': (client, [id]) => client.pipelineStages.list(id!),
  'pipelineStages.run': (client, [id]) => client.pipelineStages.run(id!),
  'pipelineStages.runSteps': (client, [id]) => client.pipelineStages.runSteps(id!),
  pull: (client, [id]) => client.pull(id!),
  queryContentSourcePosts: (client, [id]) => client.queryContentSourcePosts(id!, {}),
  queryContentSourceProcessed: (client, [id]) => client.queryContentSourceProcessed(id!, {}),
  'subjects.calendar': (client) => client.subjects.calendar({ from: '2026-01-01', to: '2026-12-31' }),
  'subjects.events': (client) => client.subjects.events(),
  'subjects.get': (client, [id]) => client.subjects.get(id!),
  'subjects.posts': (client, [id]) => client.subjects.posts(id!),
  'subjects.search': (client) => client.subjects.search(),
};

/** The kit's calls that change something, read bytes or follow the hub: none of them has a recorded page. */
const Unrecorded = [
  'cancelRun',
  'declarePipeline',
  'getContentSourceAsset',
  'pipelineStages.save',
  'registerTenant',
  'runFeed.subscribe',
  'saveContentSourceImagePolicy',
  'setCatalogContentSourceTurnedOn',
  'setContentSourceReading',
  'setPipelinePaused',
  'startRun',
  'subscribe',
  'updatePipeline',
];

/** The fields the contracts declare that no recorded page holds, each with why. */
const Unfilled: readonly string[] = [
  // The recorded pull reads a channel subscription, and only a selector's event carries a match.
  'DeliveryEvent.match',
  // Only a content package's plan names a target, and the recorded host declares no package.
  'PipelineModel.targetKey',
  // The processed reads serve finished tags only, which carry no error.
  'ProcessedTagsModel.errorType',
  // The recorded selector names no publisher, content source or pipeline.
  'SelectorContentSourceRef.contentPublisherId',
  'SelectorContentSourceRef.contentSourceId',
  'SelectorContentSourceRef.context',
  'SelectorContentSourceRef.pipelineId',
  // No recorded subscription bounds how long its posts may go unchecked.
  'SubscriptionModel.maxStaleness',
];

/** A page's name is its read, then what tells a second page of that read apart. */
function readOf(name: string) {
  const parts = name.split('.');
  return parts.slice(0, parts[0] === 'pipelineStages' || parts[0] === 'subjects' ? 2 : 1).join('.');
}

function isRecord(value: unknown): value is Record<string, unknown> {
  return value !== null && typeof value === 'object' && !Array.isArray(value);
}

/** Every object in the recorded answers, at any depth. */
function recordsIn(value: unknown): Record<string, unknown>[] {
  if (Array.isArray(value)) return value.flatMap(recordsIn);
  return isRecord(value) ? [value, ...Object.values(value).flatMap(recordsIn)] : [];
}

/** Says what is wrong with a text the console shows: nothing, `undefined`, or a wire code in snake_case. */
function expectWords(words: string | undefined, of: string) {
  expect(words, of).toBeTruthy();
  expect(words, of).not.toMatch(/undefined|[a-z0-9]_[a-z0-9]/i);
}

/** The types whose recorded rows hold no field they leave out. */
const Complete: readonly string[] = ['DeliveryEvent', 'SubscriptionModel'];

/** The fields the kit's results declare that no page holds, and those its complete types leave out, as `Type.field`. */
function fieldGaps() {
  const root = new URL('..', import.meta.url).pathname;
  const config = ts.readConfigFile(`${root}tsconfig.json`, ts.sys.readFile).config as object;
  const entry = `${root}src/kit/index.ts`;
  const program = ts.createProgram([entry], ts.parseJsonConfigFileContent(config, ts.sys, root).options);
  const checker = program.getTypeChecker();
  const kit = checker.getSymbolAtLocation(program.getSourceFile(entry)!)!;
  const factory = checker.getAliasedSymbol(
    checker.getExportsOfModule(kit).find((symbol) => symbol.name === 'createScfdClient')!,
  );
  const client = checker.getTypeOfSymbol(factory).getCallSignatures()[0]!.getReturnType();

  /** The value a read's result holds when it succeeds. */
  const valueOf = (read: string) => {
    const method = read.split('.').reduce((type, name) => checker.getTypeOfSymbol(type.getProperty(name)!), client);
    const result = checker.getAwaitedType(method.getCallSignatures()[0]!.getReturnType())!;
    const success = (result.isUnion() ? result.types : [result]).find((type) => type.getProperty('value'))!;
    return checker.getTypeOfSymbol(success.getProperty('value')!);
  };

  const declared = new Set<string>();
  const filled = new Set<string>();
  const undeclared = new Set<string>();
  const walk = (type: ts.Type, values: readonly unknown[], path: string) => {
    for (const member of type.isUnion() ? type.types : [type]) {
      if (!(member.flags & (ts.TypeFlags.Object | ts.TypeFlags.Intersection))) continue;
      const item = member.getNumberIndexType();
      if (item) {
        walk(
          item,
          values.flatMap((value) => (Array.isArray(value) ? value : [])),
          path,
        );
        continue;
      }
      const records = values.filter(isRecord);
      const name = member.getSymbol()?.name;
      if (name && Complete.includes(name))
        for (const key of records.flatMap(Object.keys)) if (!member.getProperty(key)) undeclared.add(`${name}.${key}`);
      for (const property of member.getProperties()) {
        const parent = property.declarations?.[0]?.parent;
        const field = `${parent && ts.isInterfaceDeclaration(parent) ? parent.name.text : path}.${property.name}`;
        const found = records.filter((record) => property.name in record).map((record) => record[property.name]);
        declared.add(field);
        if (!found.length) continue;
        filled.add(field);
        walk(checker.getTypeOfSymbol(property), found, field);
      }
    }
  };
  for (const read of Object.keys(Reads)) {
    walk(
      valueOf(read),
      pages.filter((page) => readOf(page.name) === read).map((page) => page.response.data),
      read,
    );
  }
  return {
    unfilled: [...declared].filter((field) => !filled.has(field)).sort(),
    undeclared: [...undeclared].sort(),
  };
}

describe('recorded API pages', () => {
  it('holds a page for every read of the kit, and no other', () => {
    const calls = Object.entries(createScfdClient()).flatMap(([name, member]) =>
      typeof member === 'function' ? [name] : Object.keys(member as object).map((inner) => `${name}.${inner}`),
    );

    expect(calls.sort()).toEqual([...Object.keys(Reads), ...Unrecorded].sort());
    expect([...new Set(pages.map((page) => readOf(page.name)))].sort()).toEqual(Object.keys(Reads).sort());
  });

  it.each(pages)('$name is decoded by the call that reads its route', async ({ name, request, response }) => {
    const asked: string[] = [];
    const client = createScfdClient({
      fetch: async (input, init) => {
        const url = new URL(input instanceof Request ? input.url : input, 'http://console.test');
        asked.push(`${init?.method ?? 'GET'} ${url.pathname}`);
        return Response.json(response);
      },
    });
    const ids = request.match(/[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}/g) ?? [];

    const result = await Reads[readOf(name)]!(client, ids);

    expect(asked).toEqual([request]);
    expect(result.ok, JSON.stringify(result)).toBe(true);
    expect(result.ok && result.value).toEqual(response.data);
  });

  it('holds every field the contracts declare, which leave out none of a complete type', { timeout: 60_000 }, () => {
    expect(fieldGaps()).toEqual({ unfilled: Unfilled, undeclared: [] });
  });
});

describe('words for wire values', () => {
  const source = { isAvailable: true, sections: [] } as unknown as ContentSourceOverviewModel;

  it.each<[string, readonly string[], (value: never) => string | undefined]>([
    ['run status', Object.values(RunStatus), statusWords],
    ['stop reason', Object.values(RunReasonType), stopReasonWords],
    ['fetch outcome', Object.values(FetchOutcomeType), outcomeWords],
    ['run trigger', Object.values(RunTriggerType), (value: RunTriggerType) => TriggerWords[value]],
    ['work type', Object.values(WorkType), (value: WorkType) => WorkLabels[value]],
    ['call outcome', Object.values(AiOutcome), (value: AiOutcome) => OutcomeWords[value]],
    ['call error', Object.values(AiErrorKind), errorKindWords],
    ['subject type', Object.values(PostSubjectType), subjectTypeWords],
    ['discovery walk', Object.values(DiscoveryWalkType), walkWords],
    [
      'source state',
      Object.values(ContentSourceStatus),
      (value: ContentSourceStatus) => contentSourceStateLabel({ ...source, contentSourceStatus: value }),
    ],
    [
      'overview state',
      Object.values(ContentSourceCollectionStatus),
      (value: ContentSourceCollectionStatus) =>
        contentSourceStateLabel({ ...source, contentSourceStatus: ContentSourceStatus.Active, status: value }),
    ],
    [
      'attention row',
      Object.values(ContentSourceAttentionType),
      (value: ContentSourceAttentionType) =>
        attentionFact({ type: value, severityLevel: ContentSourceAttentionSeverityLevel.Warning, count: 2 }),
    ],
  ])('names each %s', (_, values, words) => {
    for (const value of values) expectWords(words(value as never), value);
  });

  it('holds a text for each stop reason and no other', () => {
    expect(Object.keys(RunReasonWords).sort()).toEqual(Object.values(RunReasonType).sort());
  });

  it('says why each state that cannot be switched is so', () => {
    const fixed = Object.values(ContentSourceStatus).filter((state) => state !== ContentSourceStatus.Active);

    for (const state of fixed) expectWords(contentSourcePauseReason(state), state);
  });

  it('names what the recorded runs, attention rows, schedules and attempts carry', () => {
    const records = pages.flatMap((page) => recordsIn(page.response.data));
    const runs = records.filter((record) => 'triggerType' in record && 'status' in record) as unknown as RunModel[];
    const reasons = records.flatMap((record) => [record['completionReasonType'], record['reasonType']]);
    const attention = records.filter((record) => 'severityLevel' in record);
    const pipelines = records.filter((record) => 'schedules' in record) as unknown as PipelineModel[];
    const attempts = records.filter((record) => 'isPriced' in record) as unknown as ProcessedAttemptModel[];
    expect([runs, attention, pipelines, attempts].every((found) => found.length > 0)).toBe(true);

    for (const run of runs) {
      expectWords(statusWords(run.status), 'status');
      expectWords(TriggerWords[run.triggerType], 'trigger');
      if (run.fetchOutcomeType) expectWords(outcomeWords(run.fetchOutcomeType), 'outcome');
    }
    for (const reason of reasons.filter((value) => typeof value === 'string')) {
      // An attention row's reason is a fetch outcome, a run's a stop reason.
      const known = (Object.values(FetchOutcomeType) as string[]).includes(reason as string);
      expectWords(
        known ? outcomeWords(reason as FetchOutcomeType) : RunReasonWords[reason as RunReasonType],
        String(reason),
      );
    }
    for (const row of attention) expectWords(attentionFact(row as unknown as ContentSourceAttentionModel), 'attention');
    for (const pipeline of pipelines) {
      for (const schedule of pipeline.schedules) expectWords(scheduleWords(schedule), 'schedule');
      if (pipeline.autoOff) expectWords(autoOffWords(pipeline.autoOff).detail, 'turned off');
    }
    for (const attempt of attempts) {
      expectWords(OutcomeWords[attempt.outcome], 'attempt');
      if (attempt.errorKind) expectWords(errorKindWords(attempt.errorKind), 'attempt error');
    }
  });

  it('knows the capture flags the server writes', () => {
    const flags = pages
      .flatMap((page) => recordsIn(page.response.data))
      .flatMap((record) => record['captureFlags'] ?? []);

    expect([...new Set(flags)].sort()).toEqual(Object.values(CaptureFlag).sort());
  });
});
