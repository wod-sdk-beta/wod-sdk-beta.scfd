<script setup lang="ts">
import { computed } from 'vue';
import HarvestPill from './HarvestPill.vue';
import { listingOfferOf } from './ListingWords';
import PillIcon from './PillIcon.vue';
import type { PillTone } from './SourceWords';

const props = defineProps<{ transaction?: string; tone: PillTone }>();
const offer = computed(() => listingOfferOf(props.transaction));
</script>

<template>
  <HarvestPill v-if="offer" :tone="props.tone" v-bind="{ 'data-listing-offer': '' }">
    <PillIcon name="offer" />
    {{ offer }}
  </HarvestPill>
</template>
