<script setup lang="ts">
import { onScopeDispose, shallowRef, watch } from 'vue';
import type { PostProcessingModel, ProcessedPassModel } from '../../contracts';
import CaptureProcessingRow from './CaptureProcessingRow.vue';
import ProcessingPassRow from './ProcessingPassRow.vue';
import { useScfdConsole } from './ScfdConsole';

/** Every pass that processed the post in one row shape: the AI passes, then the capture processors that read it. */
defineOptions({ name: 'ProcessingPasses' });
const props = defineProps<{ contentSourceId: string; postId: string; passes: readonly ProcessedPassModel[] }>();
const session = useScfdConsole();
const processors = shallowRef<readonly PostProcessingModel[]>([]);
let read: AbortController | undefined;

async function load() {
  read?.abort();
  processors.value = [];
  if (!session.canReadPostProcessing?.value) return;
  const controller = new AbortController();
  read = controller;
  const result = await session.readPostProcessing(props.contentSourceId, props.postId, controller.signal);
  if (controller.signal.aborted || !result.ok) return;
  processors.value = result.value.filter((item) => item.contentSourceId === props.contentSourceId);
}
watch(() => [props.contentSourceId, props.postId], load, { immediate: true });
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
        :content-source-id="props.contentSourceId"
        :result="result"
      />
    </ul>
  </section>
</template>
