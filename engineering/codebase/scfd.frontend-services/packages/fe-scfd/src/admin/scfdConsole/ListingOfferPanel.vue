<script setup lang="ts">
import { computed } from 'vue';
import { ListingOfferType, type ListingProjection } from '../../contracts';
import { consoleTexts } from './ConsoleLanguage';
import { listPriceOf, textOf } from './ListingWords';

/** A listing's first offer: the rent or asking price, then its terms. Renders nothing for a listing with no offer. */
defineOptions({ name: 'ListingOfferPanel' });
const props = defineProps<{ listing: ListingProjection }>();
const texts = computed(() => consoleTexts().subjects.offer);
const offer = computed(() => props.listing.offers?.[0]);
const price = computed(() => listPriceOf(offer.value?.price, offer.value?.periodType));
const previous = computed(() => listPriceOf(offer.value?.previousPrice));
const heading = computed(() => {
  switch (offer.value?.transactionType) {
    case ListingOfferType.Rent:
      return texts.value.rent;
    case ListingOfferType.Sale:
      return texts.value.askingPrice;
    default:
      return texts.value.label;
  }
});
const terms = computed(() => {
  const { previousPrice, currencyUnstated, commission, applies, noCommission, negotiable, yes, no } = texts.value;
  const { hasCommission, isNegotiable } = offer.value ?? {};
  return [
    {
      key: 'previousPrice',
      label: previousPrice,
      value:
        previous.value &&
        (textOf(offer.value?.previousPrice?.currency) ? previous.value : `${previous.value} · ${currencyUnstated}`),
    },
    {
      key: 'commission',
      label: commission,
      value: hasCommission == null ? undefined : hasCommission ? applies : noCommission,
    },
    { key: 'negotiable', label: negotiable, value: isNegotiable == null ? undefined : isNegotiable ? yes : no },
  ].filter((item): item is { key: string; label: string; value: string } => !!item.value);
});
</script>

<template>
  <section
    v-if="price || terms.length || offer?.transactionType"
    :aria-label="texts.label"
    class="min-w-0 rounded-2xl border border-border bg-card p-5"
  >
    <h2 class="text-sm font-semibold text-muted-foreground">{{ heading }}</h2>
    <p v-if="price" class="mt-1 text-3xl font-semibold tracking-tight break-words tabular-nums">{{ price }}</p>
    <dl v-if="terms.length" class="mt-3 grid grid-cols-[minmax(0,8rem)_minmax(0,1fr)] gap-x-4 gap-y-2 text-sm">
      <template v-for="term in terms" :key="term.key">
        <dt class="text-muted-foreground">{{ term.label }}</dt>
        <dd class="min-w-0 font-medium break-words">{{ term.value }}</dd>
      </template>
    </dl>
  </section>
</template>
