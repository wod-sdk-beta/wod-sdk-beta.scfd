<script setup lang="ts">
import { onScopeDispose, shallowRef, watch } from 'vue';
import type { PostProcessingModel, ProcessedPassModel } from '../../contracts';
import CaptureProcessingRow from './CaptureProcessingRow.vue';
import ProcessingPassRow from './ProcessingPassRow.vue';
import { useScfdConsole } from './ScfdConsole';

/**
 * Every pass that processed the post, one row shape for all: the AI passes (tags, extraction) with their final call and
 * its earlier attempts, then the capture processors that read this source's captures of the post (when the host
 * serves them), each with its output.
 */
defineOptions({ name: 'ProcessingPasses' });
const props = defineProps<{ postSourceId: string; postId: string; passes: readonly ProcessedPassModel[] }>();
const session = useScfdConsole();
const processors = shallowRef<readonly PostProcessingModel[]>([]);
let read: AbortController | undefined;

async function load() {
  read?.abort();
  processors.value = [];
  if (!session.canReadPostProcessing?.value) return;
  const controller = new AbortController();
  read = controller;
  const result = await session.readPostProcessing(props.postSourceId, props.postId, controller.signal);
  if (controller.signal.aborted || !result.ok) return;
  processors.value = result.value.filter((item) => item.postSourceId === props.postSourceId);
}
watch(() => [props.postSourceId, props.postId], load, { immediate: true });
onScopeDispose(() => read?.abort());
</script>

<template>
  <section
    v-if="props.passes.length || processors.length"
    aria-label="Processing passes"
    class="min-w-0 rounded-2xl border border-border bg-card p-5"
  >
    <h2 class="text-lg font-semibold">Processing passes</h2>
    <ul class="mt-1 divide-y divide-border">
      <ProcessingPassRow v-for="pass in props.passes" :key="pass.passType" :pass="pass" />
      <CaptureProcessingRow
        v-for="result in processors"
        :key="result.captureId + ':' + result.processor"
        :post-source-id="props.postSourceId"
        :result="result"
      />
    </ul>
  </section>
</template>
