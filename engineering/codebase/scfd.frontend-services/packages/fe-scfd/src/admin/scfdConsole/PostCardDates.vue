<script setup lang="ts">
import { computed } from 'vue';
import type { InertPillVariant } from '@wod-sdk-beta/fe/presentation/display';
import PostAgePill from './PostAgePill.vue';
import { updatedAtOf } from './ContentSourceWords';
import { PostDateKind } from './PostDateKind';

const props = defineProps<{
  postedAt?: string;
  collectedAt: string;
  /** When SCFD last updated its stored copy; the updated pill shows only past a minute after `collectedAt`. */
  lastUpdatedAt?: string;
  /** When the post went gone at its source. */
  removedAt?: string;
  variant: InertPillVariant;
}>();

const updatedAt = computed(() => updatedAtOf(props.collectedAt, props.lastUpdatedAt));
</script>

<template>
  <div class="flex min-w-0 flex-wrap items-center gap-1.5">
    <PostAgePill v-if="props.postedAt" :at="props.postedAt" :kind="PostDateKind.Posted" :variant="props.variant" />
    <PostAgePill :at="props.collectedAt" :kind="PostDateKind.Collected" :variant="props.variant" />
    <PostAgePill v-if="updatedAt" :at="updatedAt" :kind="PostDateKind.Updated" :variant="props.variant" />
    <PostAgePill v-if="props.removedAt" :at="props.removedAt" :kind="PostDateKind.Removed" :variant="props.variant" />
  </div>
</template>
