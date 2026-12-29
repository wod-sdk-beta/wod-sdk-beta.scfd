<script setup lang="ts">
import { InertPill, InertPillVariant } from '@wod-sdk-beta/fe/presentation/display';
import { Tooltip } from '@wod-sdk-beta/fe/presentation/overlays';
import { CoarseHitArea } from '@wod-sdk-beta/fe/foundation/styles';
import { computed } from 'vue';
import { type ContentSourceOverviewModel, ContentSourceCollectionStatus } from '../../contracts';
import { consoleLocale } from './ConsoleLanguage';
import {
  contentSourceRunState,
  contentSourceStateLabel,
  contentSourceUnavailableReason,
} from './ContentSourcePresentation';

/** A source's state as one pill; an unavailable source's pill explains itself on hover and focus. */
defineOptions({ name: 'ContentSourceStatePill' });
const props = defineProps<{ source: ContentSourceOverviewModel }>();
const reason = computed(() => contentSourceUnavailableReason(props.source));
const label = computed(() => contentSourceStateLabel(props.source).toLocaleLowerCase(consoleLocale()));
const variant = computed(() =>
  contentSourceRunState(props.source) === ContentSourceCollectionStatus.NeedsAttention
    ? InertPillVariant.Warning
    : InertPillVariant.Neutral,
);
</script>

<template>
  <Tooltip v-if="reason" :content="reason" :open-delay="200">
    <InertPill
      :variant="variant"
      is-focusable
      class="relative z-10"
      :class="CoarseHitArea.After"
      v-bind="{ 'data-source-unavailable': '' }"
    >
      {{ label }}
      <span class="sr-only">. {{ reason }}</span>
    </InertPill>
  </Tooltip>
  <InertPill v-else :variant="variant">{{ label }}</InertPill>
</template>
