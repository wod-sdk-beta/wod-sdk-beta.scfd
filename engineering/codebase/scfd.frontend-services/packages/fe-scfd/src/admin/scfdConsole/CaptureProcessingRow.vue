<script setup lang="ts">
import { InertPill, InertPillShape, InertPillVariant } from '@wow-two-beta/fe/presentation/display';
import { computed } from 'vue';
import { CoarseHitArea, FocusRing, Size } from '@wow-two-beta/fe/foundation/styles';
import type { PostProcessingModel } from '../../contracts';

import ConsoleLink from './ConsoleLink.vue';
import PillIcon from './PillIcon.vue';
import ProviderMark from './ProviderMark.vue';
import { markAttrsOf, markLabel, shortRunId } from './ProcessedWords';

import { processorOf } from './ProcessingPassWords';

import { agoOf, dateTimeOf } from './PostSourceWords';
import { Glyph } from './PostGlyphs';

import { PlaceKind } from './PlaceKind';

import { PostSourceTab } from './PostSourceTab';

/** The boundary between a lower-case and an upper-case letter. @internal */
const CamelCaseBoundary = /([a-z])([A-Z])/g;

/** How many levels of a nested value are listed. @internal */
const MaxValueDepth = 3;

/**
 * One capture processor's result for the post, in the shape the AI passes share: the provider's mark (a reader's
 * glyph when no model answered), the processor and its model, when it ran and its run. Its fields with the captured
 * statements behind them, the raw output and the capture identifiers fold into a block below.
 */
defineOptions({ name: 'CaptureProcessingRow' });
const props = defineProps<{ postSourceId: string; result: PostProcessingModel }>();

const processor = computed(() => processorOf(props.result));
const label = computed(() =>
  processor.value.provider ? markLabel(processor.value.provider, processor.value.model) : 'Capture reader',
);
const status = computed(() => (props.result.output == null ? props.result.runStatus : 'processed'));

function record(value: unknown): Record<string, unknown> | undefined {
  return value !== null && typeof value === 'object' && !Array.isArray(value)
    ? (value as Record<string, unknown>)
    : undefined;
}
interface Field {
  key: string;
  label: string;
  status: string;
  claims: { evidence: string; value: Record<string, unknown> | undefined }[];
}
const fields = computed((): Field[] => {
  const list = record(props.result.output)?.fields;
  if (!Array.isArray(list)) return [];
  return list.flatMap((item): Field[] => {
    const field = record(item);
    if (
      !field ||
      typeof field.key !== 'string' ||
      typeof field.label !== 'string' ||
      typeof field.status !== 'string' ||
      !Array.isArray(field.claims)
    )
      return [];
    return [
      {
        key: field.key,
        label: field.label,
        status: field.status,
        claims: field.claims.flatMap((entry) => {
          const claim = record(entry);
          return claim && typeof claim.evidence === 'string'
            ? [{ evidence: claim.evidence, value: record(claim.value) }]
            : [];
        }),
      },
    ];
  });
});
const StatusWords: Record<string, string> = {
  unknown: 'Not determined',
  absent: 'Explicitly absent',
  present: 'Stated',
  conflict: 'Conflicting statements',
};
function words(value: string): string {
  return value.replace(CamelCaseBoundary, '$1 $2').replaceAll('_', ' ');
}
function valuesOf(value: Record<string, unknown> | undefined, prefix = '', depth = 0): [string, string][] {
  return Object.entries(value ?? {}).flatMap(([key, item]): [string, string][] => {
    const name = prefix + words(key);
    if (typeof item === 'string' || typeof item === 'number' || typeof item === 'boolean')
      return [[name, String(item)]];
    return depth < MaxValueDepth && record(item) ? valuesOf(record(item), name + ' · ', depth + 1) : [];
  });
}
const json = computed(() => JSON.stringify(props.result.output, null, 2));
const markLines = computed(() =>
  props.result.processedAtUtc ? [`Ran ${dateTimeOf(props.result.processedAtUtc)}`] : [],
);
</script>

<template>
  <li class="flex min-w-0 items-start gap-3 py-4" v-bind="{ 'data-processor': props.result.processor }">
    <span class="shrink-0" v-bind="{ 'data-pass-brand': '' }">
      <ProviderMark
        v-if="processor.provider"
        :provider="processor.provider"
        :model="processor.model"
        :lines="markLines"
      />
      <InertPill
        v-else
        :variant="InertPillVariant.Surface"
        :size="Size.Xl"
        :shape="InertPillShape.Circle"
        is-outlined
        is-focusable
        v-bind="markAttrsOf(label)"
      >
        <PillIcon :name="Glyph.Posted" :size="18" />
      </InertPill>
    </span>
    <div class="grid min-w-0 flex-1 gap-1.5">
      <div class="flex min-w-0 flex-wrap items-center gap-x-2 gap-y-1">
        <span class="text-sm font-semibold break-all">{{ processor.schema }}</span>
        <span class="text-sm text-muted-foreground">{{ label }}</span>
        <InertPill :variant="InertPillVariant.Outline">
          {{ props.result.isCurrent ? 'current capture' : 'older capture' }}
        </InertPill>
        <InertPill :variant="props.result.output == null ? InertPillVariant.Warning : InertPillVariant.Outline">
          {{ status }}
        </InertPill>
      </div>
      <dl class="flex flex-wrap items-center gap-x-5 gap-y-1 text-xs">
        <div v-if="props.result.processedAtUtc" class="flex gap-1.5">
          <dt class="text-muted-foreground">Ran</dt>
          <dd class="font-semibold tabular-nums" :title="agoOf(props.result.processedAtUtc)">
            {{ dateTimeOf(props.result.processedAtUtc) }}
          </dd>
        </div>
        <div v-if="processor.promptVersion !== undefined" class="flex gap-1.5">
          <dt class="text-muted-foreground">Prompt</dt>
          <dd class="font-semibold">p{{ processor.promptVersion }}</dd>
        </div>
        <div class="flex items-center gap-1.5">
          <dt class="text-muted-foreground">Run</dt>
          <dd class="font-semibold" :title="props.result.runId">
            <ConsoleLink
              :to="{ kind: PlaceKind.Source, id: props.postSourceId, tab: PostSourceTab.Runs, run: props.result.runId }"
              class="relative text-primary hover:underline"
              :class="CoarseHitArea.After"
            >
              {{ shortRunId(props.result.runId) }}
            </ConsoleLink>
          </dd>
        </div>
      </dl>
      <p v-if="props.result.output == null" class="text-sm text-muted-foreground">
        {{
          props.result.isReviewRequired
            ? 'Automatic retries stopped. Review the run before processing a new capture or prompt version.'
            : 'No completed output was saved for this attempt. See the run for its progress or error.'
        }}
      </p>
      <details v-else class="text-xs" v-bind="{ 'data-processor-output': '' }">
        <summary
          class="w-fit cursor-pointer rounded-sm text-muted-foreground hover:text-foreground"
          :class="FocusRing.Default"
        >
          Output{{ fields.length ? ` · ${fields.length} fields` : '' }}
        </summary>
        <div v-if="fields.length" class="mt-3 grid gap-3 @xl/main:grid-cols-2">
          <section
            v-for="field in fields"
            :key="field.key"
            :aria-label="field.label"
            class="min-w-0 rounded-lg border border-border p-3 text-sm"
          >
            <div class="flex flex-wrap items-center justify-between gap-2">
              <h4 class="font-semibold">{{ field.label }}</h4>
              <span class="text-xs text-muted-foreground">{{ StatusWords[field.status] ?? field.status }}</span>
            </div>
            <div v-for="(claim, index) in field.claims" :key="index" class="mt-3">
              <dl v-if="valuesOf(claim.value).length" class="mb-2 flex flex-wrap gap-x-4 gap-y-1">
                <div v-for="[key, value] in valuesOf(claim.value)" :key="key" class="flex gap-1">
                  <dt class="text-muted-foreground capitalize">{{ key }}:</dt>
                  <dd>{{ value }}</dd>
                </div>
              </dl>
              <blockquote class="border-s-2 border-primary/40 ps-3 break-words whitespace-pre-wrap">
                {{ claim.evidence }}
              </blockquote>
            </div>
          </section>
        </div>
        <pre class="mt-3 max-h-96 overflow-auto rounded-lg bg-muted/30 p-3 break-all whitespace-pre-wrap">{{
          json
        }}</pre>
        <p class="mt-2 break-all text-muted-foreground">
          Capture {{ props.result.captureId }} · link {{ props.result.linkId }}
        </p>
      </details>
    </div>
  </li>
</template>
