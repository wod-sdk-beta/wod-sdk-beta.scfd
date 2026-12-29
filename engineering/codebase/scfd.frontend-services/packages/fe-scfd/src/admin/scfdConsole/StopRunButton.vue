<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, ref, useTemplateRef } from 'vue';
import { Square } from 'lucide-vue-next';
import { Icon } from '@wod-sdk-beta/fe/foundation/icons';
import { CoarseHitArea, Size } from '@wod-sdk-beta/fe/foundation/styles';
import { Button, ButtonVariant } from '@wod-sdk-beta/fe/presentation/actions';
import {
  AlertModal,
  AlertModalAction,
  AlertModalCancel,
  AlertModalContent,
  ModalDescription,
  ModalFooter,
  ModalHeader,
  ModalTitle,
} from '@wod-sdk-beta/fe/presentation/overlays';
import type { RunModel } from '../../contracts/EngineModels';
import { isActiveRun } from './ConsoleFormat';
import { consoleTexts } from './ConsoleLanguage';
import { workLabelOf } from './PipelineActivity';
import { useScfdConsole } from './ScfdConsole';

/** Stops a stage's run once the operator confirms it; the caller shows it only while the run works. */
defineOptions({ name: 'StopRunButton' });

const props = defineProps<{
  run: RunModel;
  /** Whether it stands in a line of small controls, as its icon alone. */
  isCompact?: boolean;
}>();
const emit = defineEmits<{ stopped: [] }>();

/** The question while it is on screen, also while it closes. @internal */
const QuestionSelector = '[role="alertdialog"]';

const session = useScfdConsole();
const words = computed(() => consoleTexts().pipelines.stop);
const stage = computed(() => workLabelOf(props.run.type));
const isAsking = ref(false);
const isSending = ref(false);
/** The run the server already stopped, until the page reads it back. */
const stoppedId = ref<string>();
const isEnding = computed(() => stoppedId.value === props.run.id || !isActiveRun(props.run));
const button = useTemplateRef<{ el?: HTMLElement | null; $el?: HTMLElement }>('button');

async function stop() {
  if (isSending.value || isEnding.value) return;
  const { id } = props.run;
  isSending.value = true;
  try {
    if (!(await session.stopRun(id))) return;
    stoppedId.value = id;
    emit('stopped');
  } finally {
    isSending.value = false;
  }
}

// The button goes with its run, so a focus it or its question held moves to the control beside it.
onBeforeUnmount(() => {
  const own = button.value?.el ?? button.value?.$el;
  const beside = own?.previousElementSibling;
  const focused = document.activeElement;
  // The question may still be closing; Safari focuses the box around it.
  const isInQuestion = !!(focused?.closest(QuestionSelector) ?? focused?.querySelector(QuestionSelector));
  // A browser drops the focus of a button that is disabled while it sends.
  const isDropped = (isSending.value || !!stoppedId.value) && (!focused || focused === document.body);
  if ((own === focused || isInQuestion || isDropped) && beside instanceof HTMLElement) {
    void nextTick(() => beside.focus({ preventScroll: true }));
  }
});
</script>

<template>
  <Button
    ref="button"
    :size="Size.Sm"
    :variant="isCompact ? ButtonVariant.Ghost : ButtonVariant.Outline"
    :is-loading="isSending"
    :is-disabled="isEnding || session.pending.value"
    :aria-label="words.stopStage(stage)"
    :class="isCompact && ['relative size-7 shrink-0 p-0 text-foreground', CoarseHitArea.After]"
    v-bind="{ 'data-stop-run': '' }"
    @click="isAsking = true"
  >
    <Icon v-if="isCompact" :icon="Square" :size="12" fill="currentColor" />
    <template v-else>{{ words.stop }}</template>
  </Button>
  <AlertModal v-model:open="isAsking">
    <AlertModalContent>
      <ModalHeader>
        <ModalTitle>{{ words.ask(stage) }}</ModalTitle>
        <ModalDescription>{{ words.effect }}</ModalDescription>
      </ModalHeader>
      <ModalFooter>
        <AlertModalCancel>{{ words.keepRunning }}</AlertModalCancel>
        <AlertModalAction @action="stop">{{ words.stop }}</AlertModalAction>
      </ModalFooter>
    </AlertModalContent>
  </AlertModal>
</template>
