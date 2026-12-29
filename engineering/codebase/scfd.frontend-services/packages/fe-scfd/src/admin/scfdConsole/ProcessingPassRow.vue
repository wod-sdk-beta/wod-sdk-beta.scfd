<script setup lang="ts">
import { InertPill, InertPillShape, InertPillVariant } from '@wod-sdk-beta/fe/presentation/display';
import { CoarseHitArea, FocusRing, Size } from '@wod-sdk-beta/fe/foundation/styles';
import { computed } from 'vue';
import { type ProcessedAttemptModel, type ProcessedPassModel, AiOutcome, ExtractionStatus } from '../../contracts';

import ParkedPassPill from './ParkedPassPill.vue';
import PillIcon from './PillIcon.vue';
import ProviderMark from './ProviderMark.vue';
import { consoleTexts } from './ConsoleLanguage';
import { costText, latencyText, markAttrsOf, markLabel, tokensDetail } from './ModelAnswerWords';
import {
  PassWords,
  shortRunId,
  attemptCostText,
  attemptsOf,
  errorKindWords,
  failureReasonWords,
  OutcomeWords,
  passStatusWords,
  totalCostText,
} from './ProcessingPassWords';

import { agoOf, dateTimeOf } from './DateWords';
import { Glyph } from './PostGlyphs';

/** One pass over a processed post: its mark, model and final call's figures, with its other calls folded away. */
defineOptions({ name: 'ProcessingPassRow' });
const props = defineProps<{ postId: string; pass: ProcessedPassModel }>();

const texts = computed(() => consoleTexts().processing.passes);
const answer = computed(() => props.pass.answer);
const label = computed(() => markLabel(answer.value.provider, answer.value.model, answer.value.rule));
const calls = computed(() => attemptsOf(props.pass));
const final = computed(() => calls.value.final);
const ranAt = computed(() => final.value?.atUtc ?? answer.value.answeredAt);

/** The final call's figures; the answer's own when the inference log holds no row for it. */
const figures = computed(() => {
  const call = final.value;
  const rule = answer.value.rule;
  const words = texts.value;
  return [
    { key: 'ran', label: words.ran, value: dateTimeOf(ranAt.value), title: agoOf(ranAt.value) },
    {
      key: 'duration',
      label: words.duration,
      value: rule ? undefined : (latencyText(call?.latencyMs ?? answer.value.latencyMs) ?? '—'),
    },
    {
      key: 'cost',
      label: words.cost,
      value: rule ? undefined : call ? attemptCostText(call) : (costText(answer.value.costMicroUsd) ?? words.notLogged),
      title: call || answer.value.costMicroUsd !== undefined ? undefined : words.noRow,
    },
    { key: 'tokens', label: words.tokens, value: tokensDetail(call ?? answer.value) || undefined },
    {
      key: 'prompt',
      label: words.prompt,
      value:
        answer.value.promptVersion !== undefined && answer.value.promptVersion !== null
          ? `p${answer.value.promptVersion}`
          : undefined,
    },
    { key: 'rule', label: words.rule, value: rule },
    { key: 'run', label: words.run, value: shortRunId(props.pass.inferenceId), title: props.pass.inferenceId },
  ].filter((figure): figure is { key: string; label: string; value: string; title?: string } => !!figure.value);
});
const othersCost = computed(() => totalCostText(calls.value.others));
/** An other call's detail: its error kind and message, else the model that answered it. */
const attemptDetail = (attempt: ProcessedAttemptModel) =>
  [errorKindWords(attempt.errorKind), attempt.error].filter(Boolean).join(' · ') ||
  markLabel(attempt.provider, attempt.model);
const markLines = computed(() => [texts.value.ranAt(dateTimeOf(ranAt.value))]);
</script>

<template>
  <li class="flex min-w-0 items-start gap-3 py-4" v-bind="{ 'data-pass': props.pass.passType }">
    <span class="shrink-0" v-bind="{ 'data-pass-brand': '' }">
      <InertPill
        v-if="answer.rule"
        :variant="InertPillVariant.Surface"
        :size="Size.Xl"
        :shape="InertPillShape.Circle"
        is-outlined
        is-focusable
        class="relative"
        :class="CoarseHitArea.After"
        v-bind="markAttrsOf(label)"
      >
        <PillIcon :name="Glyph.Section" :size="18" />
      </InertPill>
      <ProviderMark v-else :provider="answer.provider" :model="answer.model" :lines="markLines" />
    </span>
    <div class="grid min-w-0 flex-1 gap-1.5">
      <div class="flex min-w-0 flex-wrap items-center gap-x-2 gap-y-1">
        <span class="text-sm font-semibold">{{ PassWords[props.pass.passType] ?? props.pass.passType }}</span>
        <span class="text-sm text-muted-foreground">{{ label }}</span>
        <InertPill
          v-if="props.pass.status !== ExtractionStatus.Done"
          :variant="InertPillVariant.Warning"
          v-bind="{ 'data-pass-status': '' }"
        >
          {{ passStatusWords(props.pass.status) }}
        </InertPill>
        <ParkedPassPill
          v-if="props.pass.isParked"
          :post-id="props.postId"
          :pass-type="props.pass.passType"
          :status="props.pass.status"
          :failure-count="props.pass.failureCount"
          :error-type="props.pass.errorType"
        />
        <InertPill v-if="calls.total > 1" :variant="InertPillVariant.Outline" v-bind="{ 'data-final-attempt': '' }">
          {{ texts.finalAttempt(calls.number, calls.total) }}
        </InertPill>
      </div>
      <p v-if="props.pass.errorType" class="text-sm break-words text-muted-foreground">
        {{ failureReasonWords(props.pass.errorType) }}
      </p>
      <dl class="flex flex-wrap gap-x-5 gap-y-1 text-xs">
        <div v-for="figure in figures" :key="figure.key" class="flex gap-1.5">
          <dt class="text-muted-foreground">{{ figure.label }}</dt>
          <dd class="font-semibold tabular-nums" :title="figure.title">{{ figure.value }}</dd>
        </div>
      </dl>
      <details v-if="calls.others.length" class="group text-xs" v-bind="{ 'data-other-attempts': '' }">
        <summary
          class="w-fit cursor-pointer rounded-sm text-muted-foreground hover:text-foreground"
          :class="['relative', CoarseHitArea.After, FocusRing.Default]"
        >
          {{ calls.othersBefore ? texts.previousAttempts : texts.otherAttempts }} · {{ calls.others.length }}
          <template v-if="othersCost">· {{ othersCost }}</template>
        </summary>
        <ul class="mt-2 grid gap-1.5">
          <li
            v-for="attempt in calls.others"
            :key="attempt.id"
            class="grid min-w-0 gap-x-3 gap-y-1 rounded-lg border border-border px-3 py-2 @xl/main:grid-cols-[auto_auto_minmax(0,1fr)_auto] @xl/main:items-center"
            v-bind="{ 'data-attempt': attempt.outcome }"
          >
            <time :datetime="attempt.atUtc" class="font-medium whitespace-nowrap" :title="agoOf(attempt.atUtc)">
              {{ dateTimeOf(attempt.atUtc) }}
            </time>
            <InertPill
              :variant="attempt.outcome === AiOutcome.Succeeded ? InertPillVariant.Success : InertPillVariant.Warning"
              class="w-fit"
            >
              {{ OutcomeWords[attempt.outcome] }}
            </InertPill>
            <span class="min-w-0 break-words text-muted-foreground">{{ attemptDetail(attempt) }}</span>
            <span class="whitespace-nowrap tabular-nums">
              {{ latencyText(attempt.latencyMs) }} · {{ attemptCostText(attempt) }}
            </span>
          </li>
        </ul>
      </details>
    </div>
  </li>
</template>
