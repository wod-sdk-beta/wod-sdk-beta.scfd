<script setup lang="ts">
import { computed } from 'vue';
import { ListingOfferType, type ListingProjection } from '../../contracts';
import { listPriceOf, textOf } from './ListingWords';

/** A listing's first offer: the rent or asking price, then its terms. Renders nothing for a listing with no offer. */
defineOptions({ name: 'ListingOfferPanel' });
const props = defineProps<{ listing: ListingProjection }>();
const offer = computed(() => props.listing.offers?.[0]);
const price = computed(() => listPriceOf(offer.value?.price, offer.value?.periodType));
const previous = computed(() => listPriceOf(offer.value?.previousPrice));
const heading = computed(() => {
  switch (offer.value?.transactionType) {
    case ListingOfferType.Rent:
      return 'Rent';
    case ListingOfferType.Sale:
      return 'Asking price';
    default:
      return 'Offer';
  }
});
const terms = computed(() =>
  [
    {
      label: 'Previous price',
      value:
        previous.value &&
        (textOf(offer.value?.previousPrice?.currency) ? previous.value : `${previous.value} · currency unstated`),
    },
    {
      label: 'Commission',
      value: offer.value?.hasCommission == null ? undefined : offer.value.hasCommission ? 'Applies' : 'None',
    },
    {
      label: 'Negotiable',
      value: offer.value?.isNegotiable == null ? undefined : offer.value.isNegotiable ? 'Yes' : 'No',
    },
  ].filter((item): item is { label: string; value: string } => !!item.value),
);
</script>

<template>
  <section
    v-if="price || terms.length || offer?.transactionType"
    aria-label="Offer"
    class="min-w-0 rounded-2xl border border-border bg-card p-5"
  >
    <h2 class="text-sm font-semibold text-muted-foreground">{{ heading }}</h2>
    <p v-if="price" class="mt-1 text-3xl font-semibold tracking-tight break-words tabular-nums">{{ price }}</p>
    <dl v-if="terms.length" class="mt-3 grid grid-cols-[minmax(0,8rem)_minmax(0,1fr)] gap-x-4 gap-y-2 text-sm">
      <template v-for="term in terms" :key="term.label">
        <dt class="text-muted-foreground">{{ term.label }}</dt>
        <dd class="min-w-0 font-medium break-words">{{ term.value }}</dd>
      </template>
    </dl>
  </section>
</template>
