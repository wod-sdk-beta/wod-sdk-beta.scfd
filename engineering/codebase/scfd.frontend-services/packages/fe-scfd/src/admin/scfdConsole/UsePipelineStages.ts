import { computed, ref, toValue, watch, type MaybeRefOrGetter } from 'vue';
import type { PipelineStageModel } from '../../contracts/PipelineStagesModel';
import { createLatestRead, createReadSlot, timed } from './ConsoleRead';
import { ReadState } from './ReadState';
import { useScfdConsole } from './ScfdConsole';

export const PipelinePollMs = 4000;

/** Shares the stage snapshot and refresh behavior between the source tab and the pipeline page. */
export function usePipelineStages(pipelineId: MaybeRefOrGetter<string>) {
  const session = useScfdConsole();
  const client = computed(() => session.client.value?.pipelineStages);
  const { data: stages, state: readState, land, reset } = createReadSlot<readonly PipelineStageModel[]>([]);
  /** True from a change until it is read back, so no stage is edited from its values before that change. */
  const isRefreshing = ref(false);
  const read = createLatestRead(async (signal) => {
    const api = client.value;
    const id = toValue(pipelineId);
    if (api && id) await land(signal, () => api.list(id, timed(signal)));
  });

  watch(
    [client, () => toValue(pipelineId)],
    (_now, _before, cancel) => {
      reset();
      void read.start();
      const timer = window.setInterval(() => {
        if (!read.isReading && !document.hidden) void read.start();
      }, PipelinePollMs);
      cancel(() => {
        read.cancel();
        window.clearInterval(timer);
      });
    },
    { immediate: true },
  );

  async function refresh() {
    isRefreshing.value = true;
    try {
      await read.start();
    } finally {
      isRefreshing.value = false;
    }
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
