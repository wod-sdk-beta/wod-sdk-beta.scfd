<script setup lang="ts">
import { computed } from 'vue';
import { DollarSign, Euro, House, MapPin, RussianRuble } from 'lucide-vue-next';
import { MapLinks } from '@wow-two-beta/fe/domain/maps';
import { Icon, type IconAdapter } from '@wow-two-beta/fe/foundation/icons';
import type { SourceListingSummary } from '../../contracts';
import HarvestPill from './HarvestPill.vue';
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

/**
 * A listing's facts on a card. The Posts card shows the price and the listing's general category, `Real estate`, and
 * leaves out the place and the offer: publishers often submit the form's default address and pick rent or sale wrongly.
 * A row shows the category beside the price; the grid card shows it on its photo instead. A `processed` card keeps the
 * offer, the district and city and the map links, and adds the parsed property facts.
 *
 * A shrinkable pill holds its words in one label span, where a bare icon would sit on a line of its own; each icon pill
 * holds its icon and words in one row (`data-pill-row`) so the icon stays on the words' line and the words truncate,
 * with the full value in the pill's `title`.
 */
defineOptions({ name: 'ListingCardFacts' });
const props = defineProps<{ listing: SourceListingSummary; onImage?: boolean; processed?: boolean }>();

/** The glyph in front of an amount, by ISO code; a code without one shows itself. @internal */
const CurrencyIcons: Readonly<Record<string, IconAdapter>> = {
  USD: DollarSign,
  EUR: Euro,
  RUB: RussianRuble,
  UZS: SomIcon,
};

const price = computed(() => cardPriceOf(props.listing.price, props.listing.period));
const currencyIcon = computed(() => (price.value?.kind === 'amount' ? CurrencyIcons[price.value.currency] : undefined));
const facts = computed(() => (props.processed ? factsOf(props.listing) : []));
const places = computed(() => (props.processed ? placePillsOf(props.listing) : []));
const mapQuery = computed(() => (props.processed ? placeOfListing(props.listing) : ''));
/** `onImage` facts rest on a card's blurred panel, so they take its `frost` tint. */
const tone = computed(() => (props.onImage ? 'frost' : 'outline'));
const rowOffer = computed(() => !props.onImage && props.processed && listingOfferOf(props.listing.transaction));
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
      <HarvestPill
        v-if="price"
        :tone="tone"
        :size="props.onImage ? 'md' : 'sm'"
        shrinkable
        v-bind="{ title: price.title, 'data-listing-price': price.kind }"
      >
        <span v-if="price.kind === 'amount'" class="flex min-w-0 items-center gap-1" v-bind="{ 'data-pill-row': '' }">
          <Icon
            v-if="currencyIcon"
            :icon="currencyIcon"
            :size="props.onImage ? 14 : 12"
            :aria-label="currencyNameOf(price.currency)"
            class="shrink-0"
            v-bind="{ 'data-currency': price.currency }"
          />
          <span v-else class="shrink-0" v-bind="{ 'data-currency': price.currency }">{{ price.currency }}</span>
          <span class="min-w-0 truncate font-bold tabular-nums" :class="{ 'text-sm': props.onImage }">
            {{ price.amount }}
          </span>
          <span v-if="price.per" class="min-w-0 shrink-[2] truncate">/ {{ price.per }}</span>
        </span>
        <span v-else class="truncate">{{ price.title }}</span>
      </HarvestPill>
      <ListingOfferPill v-if="rowOffer" :transaction="props.listing.transaction" :tone="tone" />
      <HarvestPill v-if="rowCategory" :tone="tone" v-bind="{ 'data-listing-category': '' }">
        <House :size="12" class="shrink-0" aria-hidden="true" />
        {{ ListingCategoryWord }}
      </HarvestPill>
    </div>
    <ul v-if="facts.length" class="flex min-w-0 flex-wrap items-center gap-1.5" aria-label="Property facts">
      <li v-for="fact in facts" :key="fact" class="min-w-0">
        <HarvestPill :tone="tone" shrinkable v-bind="{ title: fact }">
          <span class="truncate">{{ fact }}</span>
        </HarvestPill>
      </li>
    </ul>
    <div v-if="places.length" class="flex min-w-0 items-center gap-1.5">
      <ul class="flex min-w-0 items-center gap-1.5" aria-label="Place">
        <li v-for="(place, index) in places" :key="place.key" class="min-w-0">
          <HarvestPill :tone="tone" shrinkable v-bind="{ title: place.title, 'data-listing-place': place.key }">
            <span class="flex min-w-0 items-center gap-1" v-bind="{ 'data-pill-row': '' }">
              <MapPin v-if="index === 0" :size="12" class="shrink-0" aria-hidden="true" />
              <span class="min-w-0 truncate">{{ place.text }}</span>
            </span>
          </HarvestPill>
        </li>
      </ul>
      <MapLinks v-if="mapQuery" :query="mapQuery" class="relative z-10 shrink-0" />
    </div>
  </div>
</template>
