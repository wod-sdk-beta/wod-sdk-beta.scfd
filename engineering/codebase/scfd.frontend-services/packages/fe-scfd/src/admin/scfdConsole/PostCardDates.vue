<script setup lang="ts">
import { computed } from 'vue';
import type { InertPillVariant } from '@wow-two-beta/fe/presentation/display';
import type { SourceListingSummary } from '../../contracts';
import PostAgePill from './PostAgePill.vue';
import { updatedAtOf } from './SourceWords';

const props = defineProps<{
  postedAt?: string;
  collectedAt: string;
  /** When SCFD last updated its stored copy; the updated pill shows only past a minute after `collectedAt`. */
  changedAt?: string;
  listing?: SourceListingSummary;
  variant: InertPillVariant;
}>();

const updatedAt = computed(() => updatedAtOf(props.collectedAt, props.changedAt));
const availableFrom = computed(() => {
  const listing = props.listing;
  return listing?.propertyKind === 'apartment' && listing.transaction === 'rent' ? listing.availableFrom : undefined;
});
</script>

<template>
  <div class="flex min-w-0 flex-wrap items-center gap-1.5">
    <PostAgePill v-if="props.postedAt" :at="props.postedAt" kind="posted" :variant="props.variant" />
    <PostAgePill :at="props.collectedAt" kind="collected" :variant="props.variant" />
    <PostAgePill v-if="updatedAt" :at="updatedAt" kind="updated" :variant="props.variant" />
    <PostAgePill v-if="availableFrom" :at="availableFrom" kind="available" :variant="props.variant" />
  </div>
</template>
