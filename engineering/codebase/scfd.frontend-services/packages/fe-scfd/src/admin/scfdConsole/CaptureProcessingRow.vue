<script setup lang="ts">
import { InertPill, InertPillShape, InertPillVariant } from '@wod-sdk-beta/fe/presentation/display';
import { computed } from 'vue';
import { CoarseHitArea, FocusRing, Size } from '@wod-sdk-beta/fe/foundation/styles';
import type { PostProcessingModel } from '../../contracts';

import { wordsOfCode } from './CodeWords';
import ConsoleLink from './ConsoleLink.vue';
import { ProcessingTexts } from './texts/processing/ProcessingTexts';
import { RunsTexts } from './texts/runs/RunsTexts';
import PillIcon from './PillIcon.vue';
import ProviderMark from './ProviderMark.vue';
import { markAttrsOf, markLabel } from './ModelAnswerWords';
import { shortRunId, processorOf } from './ProcessingPassWords';

import { agoOf, dateTimeOf } from './DateWords';
import { Glyph } from './PostGlyphs';

import { PlaceKind } from './PlaceKind';

import { ContentSourceTab } from './ContentSourceTab';

/** The boundary between a lower-case and an upper-case letter. @internal */
const CamelCaseBoundary = /([a-z])([A-Z])/g;

/** How many levels of a nested value are listed. @internal */
const MaxValueDepth = 3;

/** One capture processor's result for the post, in the AI passes' shape, its details folded into a block below. */
defineOptions({ name: 'CaptureProcessingRow' });
const props = defineProps<{ contentSourceId: string; result: PostProcessingModel }>();

const texts = ProcessingTexts;
const processor = computed(() => processorOf(props.result));
const label = computed(() =>
  processor.value.provider ? markLabel(processor.value.provider, processor.value.model) : texts.capture.reader,
);
const status = computed(() =>
  props.result.output == null ? wordsOfCode(RunsTexts.statuses, props.result.runStatus) : texts.capture.processed,
);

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
  props.result.processedAtUtc ? [texts.passes.ranAt(dateTimeOf(props.result.processedAtUtc))] : [],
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
        class="relative"
        :class="CoarseHitArea.After"
        v-bind="markAttrsOf(label)"
      >
        <PillIcon :name="Glyph.Other" :size="18" />
      </InertPill>
    </span>
    <div class="grid min-w-0 flex-1 gap-1.5">
      <div class="flex min-w-0 flex-wrap items-center gap-x-2 gap-y-1">
        <span class="text-sm font-semibold break-all">{{ processor.schema }}</span>
        <span class="text-sm text-muted-foreground">{{ label }}</span>
        <InertPill :variant="InertPillVariant.Outline">
          {{ props.result.isCurrent ? texts.capture.current : texts.capture.older }}
        </InertPill>
        <InertPill :variant="props.result.output == null ? InertPillVariant.Warning : InertPillVariant.Outline">
          {{ status }}
        </InertPill>
      </div>
      <dl class="flex flex-wrap items-center gap-x-5 gap-y-1 text-xs">
        <div v-if="props.result.processedAtUtc" class="flex gap-1.5">
          <dt class="text-muted-foreground">{{ texts.passes.ran }}</dt>
          <dd class="font-semibold tabular-nums" :title="agoOf(props.result.processedAtUtc)">
            {{ dateTimeOf(props.result.processedAtUtc) }}
          </dd>
        </div>
        <div v-if="processor.promptVersion !== undefined" class="flex gap-1.5">
          <dt class="text-muted-foreground">{{ texts.passes.prompt }}</dt>
          <dd class="font-semibold">{{ `p${processor.promptVersion}` }}</dd>
        </div>
        <div class="flex items-center gap-1.5">
          <dt class="text-muted-foreground">{{ texts.passes.run }}</dt>
          <dd class="font-semibold" :title="props.result.runId">
            <ConsoleLink
              :to="{
                kind: PlaceKind.Source,
                id: props.contentSourceId,
                tab: ContentSourceTab.Runs,
                run: props.result.runId,
              }"
              class="relative text-primary hover:underline"
              :class="CoarseHitArea.After"
            >
              {{ shortRunId(props.result.runId) }}
            </ConsoleLink>
          </dd>
        </div>
      </dl>
      <p v-if="props.result.output == null" class="text-sm text-muted-foreground">
        {{ props.result.isReviewRequired ? texts.capture.retriesStopped : texts.capture.noOutput }}
      </p>
      <details v-else class="text-xs" v-bind="{ 'data-processor-output': '' }">
        <summary
          class="w-fit cursor-pointer rounded-sm text-muted-foreground hover:text-foreground"
          :class="['relative', CoarseHitArea.After, FocusRing.Default]"
        >
          {{ fields.length ? texts.capture.outputFields(fields.length) : texts.capture.output }}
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
              <span class="text-xs text-muted-foreground">
                {{ wordsOfCode(texts.capture.fieldStatuses, field.status) }}
              </span>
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
          {{ texts.capture.ids(props.result.captureId, props.result.linkId) }}
        </p>
      </details>
    </div>
  </li>
</template>
