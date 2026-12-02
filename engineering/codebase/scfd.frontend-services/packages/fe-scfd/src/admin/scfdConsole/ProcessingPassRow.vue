<script setup lang="ts">
import { computed } from 'vue';
import { type ProcessedAttemptModel, type ProcessedPassModel, CallOutcome, ExtractionStatus } from '../../contracts';
import CollectionPill from './CollectionPill.vue';
import PillIcon from './PillIcon.vue';
import ProviderMark from './ProviderMark.vue';
import { costText, latencyText, markLabel, PassWords, shortRunId, tokensDetail } from './ProcessedWords';
import { attemptCostText, attemptsOf, errorKindWords, OutcomeWords, totalCostText } from './ProcessingPassWords';
import { agoOf, dateTimeOf, PillTone } from './SourceWords';
import { Glyph } from './PostGlyphs';

/**
 * One pass over a processed post, in the shape every pass shares: the mark of the AI provider that answered (a rule's
 * glyph for a rule), the pass and its model, then the final call's start time, duration, cost, tokens, prompt and run.
 * The pass's other calls — a retry after a failure, an earlier re-run — fold into a block with their outcome and cost.
 */
defineOptions({ name: 'ProcessingPassRow' });
const props = defineProps<{ pass: ProcessedPassModel }>();

const answer = computed(() => props.pass.answer);
const label = computed(() => markLabel(answer.value.provider, answer.value.model, answer.value.rule));
const calls = computed(() => attemptsOf(props.pass));
const final = computed(() => calls.value.final);
const ranAt = computed(() => final.value?.atUtc ?? answer.value.answeredAt);

/** The final call's figures; the answer's own when the inference log holds no row for it. */
const figures = computed(() => {
  const call = final.value;
  const rule = answer.value.rule;
  return [
    { label: 'Ran', value: dateTimeOf(ranAt.value), title: agoOf(ranAt.value) },
    { label: 'Duration', value: rule ? undefined : (latencyText(call?.latencyMs ?? answer.value.latencyMs) ?? '—') },
    {
      label: 'Cost',
      value: rule ? undefined : call ? attemptCostText(call) : (costText(answer.value.costMicroUsd) ?? 'not logged'),
      title:
        call || answer.value.costMicroUsd !== undefined ? undefined : 'The inference log holds no row for this answer',
    },
    { label: 'Tokens', value: tokensDetail(call ?? answer.value) || undefined },
    {
      label: 'Prompt',
      value:
        answer.value.promptVersion !== undefined && answer.value.promptVersion !== null
          ? `p${answer.value.promptVersion}`
          : undefined,
    },
    { label: 'Rule', value: rule },
    { label: 'Run', value: shortRunId(props.pass.inferenceId), title: props.pass.inferenceId },
  ].filter((figure): figure is { label: string; value: string; title?: string } => !!figure.value);
});
const othersCost = computed(() => totalCostText(calls.value.others));
/** An other call's detail: its error kind and message, else the model that answered it. */
const attemptDetail = (attempt: ProcessedAttemptModel) =>
  [errorKindWords(attempt.errorKind), attempt.error].filter(Boolean).join(' · ') ||
  markLabel(attempt.provider, attempt.model);
const markLines = computed(() => [`Ran ${dateTimeOf(ranAt.value)}`]);
</script>

<template>
  <li class="flex min-w-0 items-start gap-3 py-4" v-bind="{ 'data-pass': props.pass.pass }">
    <span class="shrink-0" v-bind="{ 'data-pass-brand': '' }">
      <span
        v-if="answer.rule"
        class="inline-grid size-8 place-items-center rounded-full border border-border bg-card text-foreground"
        role="img"
        :aria-label="label"
      >
        <PillIcon :name="Glyph.Section" :size="16" />
      </span>
      <ProviderMark v-else :provider="answer.provider" :model="answer.model" :lines="markLines" />
    </span>
    <div class="grid min-w-0 flex-1 gap-1.5">
      <div class="flex min-w-0 flex-wrap items-center gap-x-2 gap-y-1">
        <span class="text-sm font-semibold">{{ PassWords[props.pass.pass] ?? props.pass.pass }}</span>
        <span class="text-sm text-muted-foreground">{{ label }}</span>
        <CollectionPill
          v-if="props.pass.status !== ExtractionStatus.Done"
          :tone="PillTone.Warning"
          v-bind="{ 'data-pass-status': '' }"
        >
          {{ props.pass.status }}
        </CollectionPill>
        <CollectionPill v-if="calls.total > 1" :tone="PillTone.Outline" v-bind="{ 'data-final-attempt': '' }">
          final attempt {{ calls.number }} of {{ calls.total }}
        </CollectionPill>
      </div>
      <p v-if="props.pass.error" class="text-sm break-words text-muted-foreground">{{ props.pass.error }}</p>
      <dl class="flex flex-wrap gap-x-5 gap-y-1 text-xs">
        <div v-for="figure in figures" :key="figure.label" class="flex gap-1.5">
          <dt class="text-muted-foreground">{{ figure.label }}</dt>
          <dd class="font-semibold tabular-nums" :title="figure.title">{{ figure.value }}</dd>
        </div>
      </dl>
      <details v-if="calls.others.length" class="group text-xs" v-bind="{ 'data-other-attempts': '' }">
        <summary
          class="w-fit cursor-pointer rounded-sm text-muted-foreground hover:text-foreground focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring"
        >
          {{ calls.othersBefore ? 'Previous attempts' : 'Other attempts' }} · {{ calls.others.length }}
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
            <CollectionPill
              :tone="attempt.outcome === CallOutcome.Succeeded ? PillTone.Success : PillTone.Warning"
              class="w-fit"
            >
              {{ OutcomeWords[attempt.outcome] ?? attempt.outcome }}
            </CollectionPill>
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
