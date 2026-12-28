<script setup lang="ts">
import { InertPill, InertPillVariant } from '@wod-sdk-beta/fe/presentation/display';
import { Tooltip } from '@wod-sdk-beta/fe/presentation/overlays';
import type { Size } from '@wod-sdk-beta/fe/foundation/styles';
import { type AiFailureReasonType, type ProcessingPassType, ExtractionStatus } from '../../contracts';
import { parkedWords, retryVerbOf } from './ProcessingPassWords';

/** Says SCFD gave a pass up; the console has no re-run, so its tooltip names the host verb. */
defineOptions({ name: 'ParkedPassPill' });
const props = defineProps<{
  postId: string;
  passType: ProcessingPassType;
  status: ExtractionStatus;
  failureCount: number;
  errorType?: AiFailureReasonType;
  /** The pill's look; the warning tone unless a photo lies under it. */
  variant?: InertPillVariant;
  size?: Size;
}>();
</script>

<template>
  <Tooltip :open-delay="150">
    <InertPill
      :variant="props.variant ?? InertPillVariant.Warning"
      :size="props.size"
      is-focusable
      class="relative z-10 shrink-0"
      v-bind="{ 'data-parked': props.passType }"
    >
      {{ parkedWords(props.failureCount) }}
    </InertPill>
    <template #content>
      <span class="grid max-w-72 gap-1 text-xs leading-4">
        <span v-if="props.errorType">Last error: {{ props.errorType }}</span>
        <span v-if="props.status === ExtractionStatus.Done">The answer shown is from an earlier try.</span>
        <span>To try again, run on the host:</span>
        <code class="break-all">{{ retryVerbOf(props.postId, props.passType) }}</code>
      </span>
    </template>
  </Tooltip>
</template>
