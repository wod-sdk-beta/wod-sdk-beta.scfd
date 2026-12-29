<script setup lang="ts">
import { computed, onScopeDispose, watch } from 'vue';
import type { PostProcessingModel, ProcessedPassModel } from '../../contracts';
import CaptureProcessingRow from './CaptureProcessingRow.vue';
import { consoleTexts } from './ConsoleLanguage';
import { createLatestRead, createReadSlot } from './ConsoleRead';
import ProcessingPassRow from './ProcessingPassRow.vue';
import ReadFailure from './ReadFailure.vue';
import { ReadState } from './ReadState';
import { useScfdConsole } from './ScfdConsole';
import { useLanguageRead } from './UseLanguageRead';

/** Every pass that processed the post in one row shape: the AI passes, then the capture processors that read it. */
defineOptions({ name: 'ProcessingPasses' });
const props = defineProps<{ contentSourceId: string; postId: string; passes: readonly ProcessedPassModel[] }>();
const session = useScfdConsole();
const texts = computed(() => consoleTexts().processing);
const { data, state, land, reset } = createReadSlot<readonly PostProcessingModel[]>([]);
const processors = computed(() => data.value.filter((item) => item.contentSourceId === props.contentSourceId));
const read = createLatestRead(async (signal) => {
  await land(signal, () => session.readPostProcessing(props.contentSourceId, props.postId, signal));
});
watch(
  () => [props.contentSourceId, props.postId],
  () => {
    reset();
    void read.start();
  },
  { immediate: true },
);
useLanguageRead(read.start);
onScopeDispose(read.cancel);
</script>

<template>
  <section
    v-if="props.passes.length || processors.length || state === ReadState.Unavailable"
    :aria-label="texts.passes.title"
    class="min-w-0 rounded-2xl border border-border bg-card p-5"
  >
    <h2 class="text-lg font-semibold">{{ texts.passes.title }}</h2>
    <ul class="mt-1 divide-y divide-border">
      <ProcessingPassRow v-for="pass in props.passes" :key="pass.passType" :post-id="props.postId" :pass="pass" />
      <CaptureProcessingRow
        v-for="result in processors"
        :key="result.captureId + ':' + result.processor"
        :content-source-id="props.contentSourceId"
        :result="result"
      />
    </ul>
    <ReadFailure :what="texts.read.processors" :state="state" :retry="read.start" class="mt-3" />
  </section>
</template>
