<script setup lang="ts">
import { computed } from 'vue';
import { InertPill, type InertPillVariant } from '@wow-two-beta/fe/presentation/display';
import { listingOfferOf } from './ListingWords';
import PillIcon from './PillIcon.vue';

/** A listing's offer, `for rent` or `for sale`, as the SDK pill at `md`; the caller picks the variant. */
defineOptions({ name: 'ListingOfferPill' });
const props = defineProps<{ transaction?: string; variant: InertPillVariant }>();
const offer = computed(() => listingOfferOf(props.transaction));
</script>

<template>
  <InertPill v-if="offer" :variant="props.variant" size="md" class="shrink-0" v-bind="{ 'data-listing-offer': '' }">
    <template #leading><PillIcon name="offer" /></template>
    {{ offer }}
  </InertPill>
</template>
