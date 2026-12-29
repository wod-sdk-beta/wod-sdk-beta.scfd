import { computed, ref, toValue, watch, type MaybeRefOrGetter } from 'vue';
import { useEventListener } from '@wod-sdk-beta/fe/foundation/dom';
import type { PipelineStageModel } from '../../contracts/PipelineStagesModel';
import { HttpStatus } from '../../to-extract/foundation/http/HttpStatus';
import { createLatestRead, createReadSlot, timed } from './ConsoleRead';
import { ReadState } from './ReadState';
import { useScfdConsole } from './ScfdConsole';
import { useLanguageRead } from './UseLanguageRead';

export const PipelinePollMs = 4000;

/** Shares the stage snapshot and refresh behavior between the source tab and the pipeline page. */
export function usePipelineStages(pipelineId: MaybeRefOrGetter<string>) {
  const session = useScfdConsole();
  const client = computed(() => session.client.value?.pipelineStages);
  const { data: stages, state: readState, land, reset } = createReadSlot<readonly PipelineStageModel[]>([]);
  /** True from a change until it is read back, so no stage is edited or run from its values before that change. */
  const isRefreshing = ref(false);
  /** The server forbids this caller the stages, so no timer asks for them until somebody does or the tab is seen. */
  let isForbidden = false;
  const read = createLatestRead(async (signal) => {
    const api = client.value;
    const id = toValue(pipelineId);
    if (!api || !id) return;
    const result = await land(signal, () => api.list(id, timed(signal)));
    if (signal.aborted) return;
    isForbidden = !result.ok && result.failure.status === HttpStatus.Forbidden;
    if (result.ok) isRefreshing.value = false;
  });

  watch(
    [client, () => toValue(pipelineId)],
    (_now, _before, cancel) => {
      reset();
      isRefreshing.value = false;
      void read.start();
      const timer = window.setInterval(() => {
        if (!isForbidden && !read.isReading && !document.hidden) void read.start();
      }, PipelinePollMs);
      cancel(() => {
        read.cancel();
        window.clearInterval(timer);
      });
    },
    { immediate: true },
  );

  useEventListener('visibilitychange', () => (isForbidden = false));
  useLanguageRead(read.start);

  function refresh() {
    isRefreshing.value = true;
    return read.start();
  }

  return {
    client,
    stages,
    /** How far the stages read has got; `missing` where the connection or the place has none to read. */
    state: computed(() => (client.value && toValue(pipelineId) ? readState.value : ReadState.Missing)),
    isRefreshing,
    refresh,
  };
}
