<script setup lang="ts">
import { computed } from 'vue';
import CollectionPill from './CollectionPill.vue';
import { listingOfferOf } from './ListingWords';
import PillIcon from './PillIcon.vue';
import type { PillTone } from './SourceWords';

const props = defineProps<{ transaction?: string; tone: PillTone }>();
const offer = computed(() => listingOfferOf(props.transaction));
</script>

<template>
  <CollectionPill v-if="offer" :tone="props.tone" v-bind="{ 'data-listing-offer': '' }">
    <template #icon><PillIcon name="offer" /></template>
    {{ offer }}
  </CollectionPill>
</template>
