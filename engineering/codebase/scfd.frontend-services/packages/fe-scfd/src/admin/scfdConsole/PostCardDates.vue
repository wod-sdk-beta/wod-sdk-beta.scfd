<script setup lang="ts">
import { computed } from 'vue';
import type { SourceListingSummary } from '../../contracts';
import PostAgePill from './PostAgePill.vue';
import { updatedAtOf, type PillTone } from './SourceWords';

const props = defineProps<{
  postedAt?: string;
  collectedAt: string;
  /** When SCFD last updated its stored copy; the updated pill shows only past a minute after `collectedAt`. */
  changedAt?: string;
  listing?: SourceListingSummary;
  tone: PillTone;
}>();

const updatedAt = computed(() => updatedAtOf(props.collectedAt, props.changedAt));
const availableFrom = computed(() => {
  const listing = props.listing;
  return listing?.propertyKind === 'apartment' && listing.transaction === 'rent' ? listing.availableFrom : undefined;
});
</script>

<template>
  <div class="flex min-w-0 flex-wrap items-center gap-1.5">
    <PostAgePill v-if="props.postedAt" :at="props.postedAt" kind="posted" :tone="props.tone" />
    <PostAgePill :at="props.collectedAt" kind="collected" :tone="props.tone" />
    <PostAgePill v-if="updatedAt" :at="updatedAt" kind="updated" :tone="props.tone" />
    <PostAgePill v-if="availableFrom" :at="availableFrom" kind="available" :tone="props.tone" />
  </div>
</template>
