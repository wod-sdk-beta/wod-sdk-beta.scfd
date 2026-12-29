import { computed, onScopeDispose, shallowRef, toValue, watch, type MaybeRefOrGetter } from 'vue';
import type { RunModel } from '../../contracts/EngineModels';
import type { PipelineStageKind } from '../../contracts/PipelineStagesModel';
import { createLatestRead, settle, timed } from './ConsoleRead';
import { useScfdConsole } from './ScfdConsole';

/** Which runs a canvas was asked to open, and where they may come from. */
export interface OpenedRunsOptions {
  /** The runs asked for, at most one per stage. */
  readonly ids: readonly string[];
  /** The runs already loaded. */
  readonly known: readonly RunModel[];
  readonly pipelineId: string;
  /** The stages the canvas draws; a run of another stage has no lane there. */
  readonly stages: readonly PipelineStageKind[];
}

/** Finds the runs a canvas shows in place of the latest ones, reading once each that is not loaded. */
export function useOpenedRuns(options: MaybeRefOrGetter<OpenedRunsOptions>) {
  const session = useScfdConsole();
  const asked = computed(() => toValue(options));
  /** The runs read here or last seen loaded, by id; nothing under an id that could not be read. */
  const fetched = shallowRef<ReadonlyMap<string, RunModel | undefined>>(new Map());
  const known = computed(() => new Map(asked.value.known.map((run) => [run.id, run])));
  const missing = computed(() => asked.value.ids.filter((id) => !known.value.has(id)));

  const read = createLatestRead(async (signal) => {
    const api = session.client.value?.pipelineStages;
    if (!api) return;
    const unread = missing.value.filter((id) => !fetched.value.get(id));
    const answers = await Promise.all(
      unread.map(async (id) => [id, await settle(() => api.run(id, timed(signal)))] as const),
    );
    if (signal.aborted) return;
    fetched.value = new Map([
      ...fetched.value,
      ...answers.map(([id, answer]) => [id, answer.ok ? answer.value : undefined] as const),
    ]);
  });

  // The client is read by a getter: a shallow ref among the sources would run this on every answer.
  watch(
    [() => session.client.value, () => missing.value.join()],
    ([api, ids], [before]) => {
      if (api !== before) fetched.value = new Map();
      if (api && ids) void read.start();
    },
    { immediate: true },
  );
  // Newer runs push an earlier one out of the loaded ones; the lane that shows it keeps it as last seen.
  watch(
    () => asked.value.ids.flatMap((id) => known.value.get(id) ?? []),
    (seen) => {
      if (seen.length) fetched.value = new Map([...fetched.value, ...seen.map((run) => [run.id, run] as const)]);
    },
    { immediate: true },
  );
  onScopeDispose(read.cancel);

  const runs = computed(() =>
    asked.value.ids.flatMap((id) => {
      const run = known.value.get(id) ?? fetched.value.get(id);
      const isDrawn = asked.value.stages.some((stage) => stage === run?.type);
      return run && isDrawn && run.pipelineId === asked.value.pipelineId ? [run] : [];
    }),
  );
  const isResolved = computed(() => missing.value.every((id) => fetched.value.has(id)));

  return {
    /** The runs that were found, in the order asked for. */
    runs,
    /** Whether every run asked for was found or could not be. */
    isResolved,
    /** Whether a run asked for could not be read, or belongs to no lane here. */
    hasLost: computed(() => isResolved.value && runs.value.length < asked.value.ids.length),
    retry: () => read.start(),
  };
}
