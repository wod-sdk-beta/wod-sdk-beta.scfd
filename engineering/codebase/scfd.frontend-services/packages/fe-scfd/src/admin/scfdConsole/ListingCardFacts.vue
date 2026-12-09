<script setup lang="ts">
import { computed } from 'vue';
import { DollarSign, Euro, House, MapPin, RussianRuble } from 'lucide-vue-next';
import { MapLinks } from '@wow-two-beta/fe/domain/maps';
import { Icon, type IconAdapter } from '@wow-two-beta/fe/foundation/icons';
import { InertPill, type InertPillVariant } from '@wow-two-beta/fe/presentation/display';
import type { ListingCardSummary } from '../../contracts';
import { CardPriceKind } from './CardPriceKind';
import ListingOfferPill from './ListingOfferPill.vue';
import {
  cardPriceOf,
  currencyNameOf,
  factsOf,
  ListingCategoryWord,
  listingOfferOf,
  placeOfListing,
  placePillsOf,
} from './ListingWords';
import SomIcon from './SomIcon.vue';
import { Size } from '@wow-two-beta/fe/foundation/styles';

/**
 * A listing's facts on a card. The Posts card shows the price and the listing's general category, `real estate`, and
 * leaves out the place and the offer: publishers often submit the form's default address and pick rent or sale wrongly.
 * A row shows the category beside the price; the grid card shows it on its photo instead. A `processed` card keeps the
 * offer, the district and city and the map links, and adds the parsed property facts.
 *
 * Every fact is the SDK pill at `md` in the `variant` the caller picks. Every icon, the price's currency glyph or code
 * included, sits in the pill's leading slot at the SDK's icon size; the label holds only words. The price keeps its
 * amount and `/ per` in one row (`data-pill-row`) so each part truncates, with the full value in the pill's `title`.
 */
defineOptions({ name: 'ListingCardFacts' });
const props = defineProps<{
  listing: ListingCardSummary;
  variant: InertPillVariant;
  onImage?: boolean;
  processed?: boolean;
}>();

/** The glyph in front of an amount, by ISO code; a code without one shows itself. @internal */
const CurrencyIcons: Readonly<Record<string, IconAdapter>> = {
  USD: DollarSign,
  EUR: Euro,
  RUB: RussianRuble,
  UZS: SomIcon,
};

const price = computed(() => cardPriceOf(props.listing.price, props.listing.periodType));
const currencyIcon = computed(() =>
  price.value?.kind === CardPriceKind.Amount ? CurrencyIcons[price.value.currency] : undefined,
);
const facts = computed(() => (props.processed ? factsOf(props.listing) : []));
const places = computed(() => (props.processed ? placePillsOf(props.listing) : []));
const mapQuery = computed(() => (props.processed ? placeOfListing(props.listing) : ''));
const rowOffer = computed(() => !props.onImage && props.processed && listingOfferOf(props.listing.transactionType));
const rowCategory = computed(() => !props.onImage && !props.processed);
</script>

<template>
  <div
    v-if="price || facts.length || places.length || rowOffer || rowCategory"
    class="min-w-0"
    :class="props.onImage ? 'grid gap-1.5' : 'flex flex-wrap items-center gap-1.5'"
    v-bind="{ 'data-listing-preview': '' }"
  >
    <div v-if="price || rowOffer || rowCategory" class="flex min-w-0 flex-wrap items-center gap-1.5">
      <InertPill
        v-if="price"
        :variant="props.variant"
        :size="Size.Md"
        is-shrinkable
        v-bind="{ title: price.title, 'data-listing-price': price.kind }"
      >
        <template v-if="price.kind === CardPriceKind.Amount" #leading>
          <Icon v-if="currencyIcon" :icon="currencyIcon" v-bind="{ 'data-currency': price.currency }" />
          <span v-else class="shrink-0" v-bind="{ 'data-currency': price.currency }">{{ price.currency }}</span>
        </template>
        <span
          v-if="price.kind === CardPriceKind.Amount"
          class="flex min-w-0 items-center gap-1"
          v-bind="{ 'data-pill-row': '' }"
        >
          <span v-if="currencyIcon" class="sr-only">{{ currencyNameOf(price.currency) }}</span>
          <span class="min-w-0 truncate font-bold tabular-nums">{{ price.amount }}</span>
          <span v-if="price.per" class="min-w-0 shrink-[2] truncate">/ {{ price.per }}</span>
        </span>
        <template v-else>{{ price.title }}</template>
      </InertPill>
      <ListingOfferPill v-if="rowOffer" :transaction="props.listing.transactionType" :variant="props.variant" />
      <InertPill
        v-if="rowCategory"
        :variant="props.variant"
        :size="Size.Md"
        class="shrink-0"
        v-bind="{ 'data-listing-category': '' }"
      >
        <template #leading><Icon :icon="House" /></template>
        {{ ListingCategoryWord }}
      </InertPill>
    </div>
    <ul v-if="facts.length" class="flex min-w-0 flex-wrap items-center gap-1.5" aria-label="Property facts">
      <li v-for="fact in facts" :key="fact" class="flex min-w-0">
        <InertPill :variant="props.variant" :size="Size.Md" is-shrinkable v-bind="{ title: fact }">
          {{ fact }}
        </InertPill>
      </li>
    </ul>
    <div v-if="places.length" class="flex min-w-0 items-center gap-1.5">
      <ul class="flex min-w-0 items-center gap-1.5" aria-label="Place">
        <li v-for="(place, index) in places" :key="place.key" class="flex min-w-0">
          <InertPill
            :variant="props.variant"
            :size="Size.Md"
            is-shrinkable
            v-bind="{ title: place.title, 'data-listing-place': place.key }"
          >
            <template v-if="index === 0" #leading><Icon :icon="MapPin" /></template>
            {{ place.text }}
          </InertPill>
        </li>
      </ul>
      <MapLinks v-if="mapQuery" :query="mapQuery" class="relative z-10 shrink-0" />
    </div>
  </div>
</template>
