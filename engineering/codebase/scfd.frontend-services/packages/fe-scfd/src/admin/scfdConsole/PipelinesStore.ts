import { ref } from 'vue';
import { ApiFailureFactory, type ApiFailure } from '@wod-sdk-beta/fe/foundation/http';
import type { Result } from '@wod-sdk-beta/fe/foundation/results';
import {
  type PipelineModel,
  type PipelineUpdate,
  type ScheduleModel,
  PipelineStatus,
  ScfdScopeConstants,
  ScheduleModeType,
  WorkType,
} from '../../contracts';
import type { AccessStore } from './AccessStore';
import type { ActionStore, WriteOperation } from './ActionStore';
import { CheckChoice } from './CheckChoice';
import type { ConsolePool } from './ConsolePool';
import { sameSection, type ContentSourceSection } from './ContentSourceSections';
import type { ContentSourcesStore } from './ContentSourcesStore';
import { ReadState } from './ReadState';

/** Why no schedule is written back while a stage change is unread. @internal */
const UnreadStageChange = ApiFailureFactory.create('transport', undefined, {
  detail: 'The pipelines could not be read since a stage changed. Try again once they load.',
});

/** The slashes at either end of a path. @internal */
const EdgeSlashes = /^\/+|\/+$/g;

/** The time zone a new schedule keeps when the console creates it. @internal */
const DefaultTimeZone = 'Asia/Tashkent';

/** A section turned on collects every six hours until an operator changes it. @internal */
const DefaultCaptureEvery = 'PT6H';

/** How often a section is checked for changes. */
export type SectionCheck = CheckChoice;

/** The intervals a check for changes runs at. @internal */
const CheckEvery: Record<Exclude<SectionCheck, 'off'>, string> = { daily: 'P1D', weekly: 'P7D' };

/** A change to one section's collecting: how often, how often it is checked, and its page limit. */
export interface SectionScheduleUpdate {
  /** Collect every this many hours. */
  readonly everyHours?: number;
  readonly check?: SectionCheck;
  /** Stop after this many pages, 1 to 20. */
  readonly maxPages?: number;
}

/** The new pipeline a source and one of its sections describe. */
interface PipelineDraft {
  readonly contentSourceId: string;
  readonly name?: string;
  /** The chosen section's URL; omitted, the pipeline follows the whole source. */
  readonly sectionUrl?: string;
  readonly isRestrictedToPath?: boolean;
  readonly everyMinutes: number;
  readonly scheduleEnabled: boolean;
}

/** A pipeline's saved schedules as an update writes them back. @internal */
function scheduleRows(pipeline: PipelineModel): Omit<ScheduleModel, 'id' | 'nextDueAtUtc'>[] {
  return pipeline.schedules.map(({ type, modeType, every, maxEvery, cron, timeZone, window, isEnabled, stage }) => ({
    type,
    modeType,
    timeZone,
    isEnabled,
    ...(every ? { every } : {}),
    ...(maxEvery ? { maxEvery } : {}),
    ...(cron ? { cron } : {}),
    ...(window ? { window } : {}),
    ...(stage ? { stage } : {}),
  }));
}

/** Turns one kind's schedule on or off; `every` also makes it a fixed interval, else its rhythm stays. @internal */
function withSchedule(rows: ReturnType<typeof scheduleRows>, type: WorkType, isEnabled: boolean, every?: string) {
  const current = rows.find((row) => row.type === type);
  if (!every) return rows.map((row) => (row === current ? { ...row, isEnabled } : row));
  // The server refuses an interval that carries a cron expression; a longest interval belongs to an adaptive one.
  const interval = {
    type,
    modeType: ScheduleModeType.Interval,
    every,
    isEnabled,
    timeZone: current?.timeZone ?? DefaultTimeZone,
    ...(current?.window ? { window: current.window } : {}),
    ...(current?.stage ? { stage: current.stage } : {}),
  };
  return current ? rows.map((row) => (row === current ? interval : row)) : [...rows, interval];
}

/** The update that keeps a pipeline as saved; a change edits its rows. @internal */
function updateOf(pipeline: PipelineModel, schedules = scheduleRows(pipeline)): PipelineUpdate {
  return {
    ...(pipeline.name ? { name: pipeline.name } : {}),
    scope: pipeline.scope,
    schedules,
  };
}

/** The workspace's pipelines: the section each follows, and every change to one. */
export function createPipelinesStore(
  pool: ConsolePool,
  access: AccessStore,
  { mutate, report, write }: ActionStore,
  contentSources: ContentSourcesStore,
) {
  const { data: pipelines } = pool.pipelines;
  const { data: overviews } = pool.overviews;
  const focusedPipelineId = ref('');
  /** Set by a stage write and cleared by a later pipelines read: until then the pool may hold its old schedule. */
  const isStageUnread = ref(false);

  function pipelineOf(id: string) {
    return pipelines.value.find((item) => item.id === id);
  }

  /** The adapter section a pipeline follows, if its address matches one. */
  function adapterOf(pipelineId: string) {
    const pipeline = pipelineOf(pipelineId);
    const owner = overviews.value.find((item) => item.sections.some((row) => row.pipelineId === pipelineId));
    const section = owner?.sections.find((item) => item.pipelineId === pipelineId);
    const contentSourceId = pipeline?.contentSourceId ?? owner?.contentSourceId;
    const url = pipeline?.scope.url ?? section?.url;
    const adapter = contentSourceId ? contentSources.adapterSectionOf(contentSourceId, url) : undefined;
    return { pipeline, section, url, adapter };
  }

  /** Names a section as the adapter does (`Fashion`), else by the name its collection was given. */
  function sectionLabel(pipelineId: string) {
    const { pipeline, section, url, adapter } = adapterOf(pipelineId);
    if (adapter) return adapter.label;
    if (pipeline && !url) return 'Whole source';
    return section?.name ?? pipeline?.name ?? 'Section';
  }

  /** A section's name and its language apart, as the adapter lists them: `Fashion` and `ru`. */
  function sectionParts(pipelineId: string): { name: string; locale?: string } {
    const adapter = adapterOf(pipelineId).adapter;
    if (!adapter) return { name: sectionLabel(pipelineId) };
    return { name: adapter.name ?? adapter.label, ...(adapter.locale ? { locale: adapter.locale } : {}) };
  }

  /** Names a pipeline as the section it follows. */
  function pipelineLabel(pipeline: PipelineModel) {
    return sectionLabel(pipeline.id);
  }

  /** Writes a stage's settings or run for a panel that shows the outcome inline; no answer carries the pipeline. */
  function writeStage<T>(operation: WriteOperation<T>) {
    return write(operation, () => {
      isStageUnread.value = true;
    });
  }

  /** Whether schedules may be written back: that would undo an unread stage change, so it is read again instead. */
  function canWriteSchedules() {
    if (!isStageUnread.value) return true;
    report(UnreadStageChange);
    void pool.refresh();
    return false;
  }

  /** Keeps the pipeline a write answered with, so the next edit builds on it. */
  function keep(result: Result<PipelineModel, ApiFailure>, signal: AbortSignal) {
    if (result.ok && !signal.aborted) pool.keepPipeline(result.value);
    return result;
  }

  /** Declares a pipeline from a source and one of its sections; resolves the new pipeline, or nothing on failure. */
  async function declarePipeline(draft: PipelineDraft): Promise<PipelineModel | undefined> {
    if (!contentSources.canCapture(draft.contentSourceId)) return undefined;
    let created: PipelineModel | undefined;
    await mutate(async (api, signal) => {
      const result = await api.declarePipeline(
        {
          contentSourceId: draft.contentSourceId,
          name: draft.name?.trim() || undefined,
          scope: draft.sectionUrl
            ? { url: draft.sectionUrl, isRestrictedToPath: draft.isRestrictedToPath ?? true }
            : {},
          isPinned: true,
          aiModeType: 'off',
          schedules: [
            {
              type: WorkType.Capture,
              modeType: ScheduleModeType.Interval,
              every: `PT${draft.everyMinutes}M`,
              isEnabled: draft.scheduleEnabled,
              timeZone: DefaultTimeZone,
            },
          ],
        },
        signal,
      );
      if (result.ok && !signal.aborted) created = result.value;
      return keep(result, signal);
    }, 'Section turned on.');
    return created;
  }

  function savePipeline(id: string, update: PipelineUpdate) {
    if (!canWriteSchedules()) return Promise.resolve(false);
    return mutate(async (api, signal) => keep(await api.updatePipeline(id, update, signal), signal), 'Section saved.');
  }

  /** Saves a custom URL as a pinned pipeline without starting or scheduling a collection. */
  async function declareCustomPipeline(contentSourceId: string, url: string, limits: PipelineUpdate['limits']) {
    if (!access.canOperate.value || !access.can(ScfdScopeConstants.pipelinesManage)) return undefined;
    const profileUrl = url.trim();
    let name = profileUrl;
    try {
      const path = new URL(profileUrl).pathname.replace(EdgeSlashes, '');
      if (path) name = decodeURIComponent(path);
    } catch {
      // Registration still validates the original URL; its label falls back to the supplied address.
    }
    let created: PipelineModel | undefined;
    await mutate(async (api, signal) => {
      const result = await api.declarePipeline(
        {
          contentSourceId,
          name: name.slice(0, 200),
          scope: { url: profileUrl, isRestrictedToPath: false, parameters: {} },
          limits,
          isPinned: true,
          aiModeType: 'off',
          schedules: [],
        },
        signal,
      );
      if (result.ok && !signal.aborted) created = result.value;
      return keep(result, signal);
    }, 'Profile saved. No collection is scheduled.');
    return created;
  }

  /** Changes run bounds without changing the saved identity, scope or schedules. */
  function savePipelineLimits(id: string, limits: NonNullable<PipelineUpdate['limits']>) {
    const pipeline = pipelineOf(id);
    if (!pipeline || !access.canOperate.value || !access.can(ScfdScopeConstants.pipelinesManage))
      return Promise.resolve(false);
    return savePipeline(id, { ...updateOf(pipeline), limits });
  }

  function setPipelinePaused(id: string, paused: boolean) {
    return mutate(
      async (api, signal) => keep(await api.setPipelinePaused(id, paused, signal), signal),
      'Section updated.',
    );
  }

  /** Turns a section's collecting on or off; on, a section nobody collects gets its own pipeline from its URL. */
  async function setSectionCollecting(
    contentSourceId: string,
    section: ContentSourceSection,
    on: boolean,
  ): Promise<boolean> {
    const existing = pipelines.value.find(
      (pipeline) =>
        pipeline.contentSourceId === contentSourceId &&
        !!pipeline.scope.url &&
        sameSection(pipeline.scope.url, section.url),
    );
    if (!existing) {
      if (!on) return true;
      const created = await declarePipeline({
        contentSourceId,
        name: `${contentSources.sourceName(contentSourceId)} · ${section.label}`,
        sectionUrl: section.url,
        isRestrictedToPath: section.isRestrictedToPath ?? true,
        everyMinutes: 360,
        scheduleEnabled: true,
      });
      return created !== undefined;
    }
    return setPipelineCollecting(existing.id, on, section.label);
  }

  /** Turns an existing section's collecting on — its capture enabled, the section resumed — or off. */
  function setPipelineCollecting(pipelineId: string, on: boolean, label = sectionLabel(pipelineId)) {
    const existing = pipelineOf(pipelineId);
    if (!existing || !canWriteSchedules()) return Promise.resolve(false);
    const capture = existing.schedules.find((row) => row.type === WorkType.Capture);
    const hasRhythm = capture !== undefined && capture.modeType !== ScheduleModeType.Manual;
    const rows = withSchedule(
      scheduleRows(existing),
      WorkType.Capture,
      on,
      on && !hasRhythm ? DefaultCaptureEvery : undefined,
    );
    return mutate(
      async (api, signal) => {
        const saved = keep(await api.updatePipeline(existing.id, updateOf(existing, rows), signal), signal);
        if (!saved.ok || !on || existing.status !== PipelineStatus.Paused) return saved;
        return keep(await api.setPipelinePaused(existing.id, false, signal), signal);
      },
      on ? `${label} is collected.` : `${label} is no longer collected.`,
    );
  }

  /** Changes how often a section is collected and checked, and where it stops. */
  function saveSectionSchedule(pipelineId: string, scheduleUpdate: SectionScheduleUpdate) {
    const pipeline = pipelineOf(pipelineId);
    if (!pipeline || !canWriteSchedules()) return Promise.resolve(false);
    let rows = scheduleRows(pipeline);
    if (scheduleUpdate.everyHours !== undefined) {
      const capture = rows.find((row) => row.type === WorkType.Capture);
      rows = withSchedule(rows, WorkType.Capture, capture?.isEnabled ?? true, `PT${scheduleUpdate.everyHours}H`);
    }
    if (scheduleUpdate.check !== undefined)
      rows = withSchedule(
        rows,
        WorkType.Check,
        scheduleUpdate.check !== CheckChoice.Off,
        scheduleUpdate.check === CheckChoice.Off ? undefined : CheckEvery[scheduleUpdate.check],
      );
    const update: PipelineUpdate = {
      ...updateOf(pipeline, rows),
      ...(scheduleUpdate.maxPages !== undefined ? { limits: { maxPages: scheduleUpdate.maxPages } } : {}),
    };
    return mutate(
      async (api, signal) => keep(await api.updatePipeline(pipelineId, update, signal), signal),
      `${sectionLabel(pipelineId)} saved.`,
    );
  }

  return {
    focusedPipelineId,
    pipelineOf,
    sectionLabel,
    sectionParts,
    pipelineLabel,
    writeStage,
    declareCustomPipeline,
    savePipelineLimits,
    setPipelinePaused,
    setSectionCollecting,
    setPipelineCollecting,
    saveSectionSchedule,
    /** Lets schedules be written back again once the pool read the pipelines. */
    noteRead() {
      if (pool.pipelines.state.value === ReadState.Ready) isStageUnread.value = false;
    },
    reset() {
      isStageUnread.value = false;
    },
  };
}
