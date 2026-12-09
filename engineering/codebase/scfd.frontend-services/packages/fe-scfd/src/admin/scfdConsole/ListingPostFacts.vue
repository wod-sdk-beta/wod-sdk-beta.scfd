<script setup lang="ts">
import { computed } from 'vue';
import { BuildYearRole, type ListingProjection } from '../../contracts';
import { areaOf, floorOf, textOf, wordOf, yearOf } from './ListingWords';

/** A JSON pointer escape for a slash. @internal */
const PointerSlash = /~1/g;

/** A JSON pointer escape for a tilde. @internal */
const PointerTilde = /~0/g;

/** Every underscore. @internal */
const Underscores = /_/g;

/**
 * A listing's parsed facts as separate panels -- the unit, the building and its finish, one per feature group, the
 * description and the values needing review -- with no wrapper of their own, so the page's grid places each one. The
 * offer is `ListingOfferPanel` and the place the page's own Place panel.
 */
defineOptions({ name: 'ListingPostFacts' });
const props = defineProps<{ listing: ListingProjection; description?: string }>();

const PanelClass = 'min-w-0 rounded-2xl border border-border bg-card p-5';
const WidePanelClass = `${PanelClass} col-span-full`;

type Fact = { label: string; value?: string };
function present(facts: Fact[]) {
  return facts.filter((item) => !!item.value);
}

/** The entries of a stored list; a value that is not a list has none, and its null entries are dropped. */
function entriesOf<Entry>(list: readonly Entry[] | undefined): Entry[] {
  return Array.isArray(list) ? list.filter((entry) => entry != null) : [];
}

const buildYearLabel = computed(() => {
  switch (props.listing.property.buildYear?.roleType) {
    case BuildYearRole.BuiltOrHandover:
      return 'Built or handed over';
    case BuildYearRole.Handover:
      return 'Handover';
    default:
      return 'Year built';
  }
});
/** What the unit is and how big: its kind, rooms, floor, areas and layout. */
const propertyFacts = computed(() => {
  const { unit, property } = props.listing;
  const bathrooms = textOf(unit.bathroomsMin);
  const ceilingHeight = textOf(unit.ceilingHeightM);
  return present([
    { label: 'Property', value: wordOf(property.type) },
    { label: 'Market', value: wordOf(property.marketSegmentType) },
    { label: 'Rooms', value: textOf(unit.rooms) },
    { label: 'Floor', value: floorOf(unit.floor, unit.buildingFloors) },
    { label: 'Total area', value: areaOf(unit.totalAreaM2) },
    { label: 'Living area', value: areaOf(unit.livingAreaM2) },
    { label: 'Kitchen area', value: areaOf(unit.kitchenAreaM2) },
    { label: 'Lot area', value: areaOf(unit.lotAreaM2) },
    {
      label: 'Layout',
      value: [wordOf(unit.layoutType), wordOf(unit.roomConnectivityType)].filter(Boolean).join(' · '),
    },
    { label: 'Bathroom', value: bathrooms ? `${bathrooms}+` : wordOf(unit.bathroomArrangementType) },
    { label: 'Ceiling height', value: ceilingHeight && `${ceilingHeight} m` },
  ]);
});
/** How it is built and kept: construction, age, finish, renovation and furnishing. */
const buildingFacts = computed(() => {
  const { unit, property } = props.listing;
  return present([
    { label: 'Construction', value: wordOf(property.constructionType) },
    { label: buildYearLabel.value, value: yearOf(property.buildYear) },
    { label: 'Finish', value: wordOf(property.finishingType) },
    { label: 'Renovation', value: wordOf(property.renovationType) },
    { label: 'Furnishing', value: wordOf(unit.furnishingType) },
  ]);
});
const factPanels = computed(() =>
  [
    { label: 'Property', facts: propertyFacts.value },
    { label: 'Building and finish', facts: buildingFacts.value },
  ].filter((panel) => panel.facts.length),
);

const scopeNames = { unit: 'In the unit', building: 'In the building', complex: 'In the complex', nearby: 'Nearby' };
const featureGroups = computed(() =>
  Object.entries(scopeNames)
    .map(([scope, label]) => ({
      label,
      items: entriesOf(props.listing.features)
        .filter((feature) => feature.scopeType === scope && feature.isPresent)
        .map((feature) => wordOf(feature.code))
        .filter(Boolean),
    }))
    .filter((group) => group.items.length),
);
const flagWords: Readonly<Record<string, string>> = {
  floorExceedsBuildingFloors: 'The stated floor exceeds the building’s floor count.',
  livingAreaExceedsTotalArea: 'The stated living area exceeds the total.',
  livingPlusKitchenExceedsTotalArea: 'The stated living and kitchen areas together exceed the total.',
  implausibleApartmentArea: 'The stated total area is unusually large for an apartment.',
  priceRangeReversed: 'The stated price range is reversed.',
  priceCurrencyConflict: 'The source supplies different currencies for the asking price.',
  priceAmountConflict: 'The source supplies different amounts for the asking price.',
  buildYearConflict: 'Construction and handover values differ.',
  unconfirmedZeroPrice: 'The publisher did not confirm that this offer is free.',
};
const flags = computed(() =>
  entriesOf(props.listing.qualityFlags)
    .map(textOf)
    .filter((flag) => flag !== undefined)
    .map((flag) => flagWords[flag] ?? wordOf(flag)),
);
const unknown = computed(() => entriesOf(props.listing.unknownValues).filter((item) => typeof item === 'object'));
function sourceLabel(path: unknown) {
  const leaf = textOf(path)
    ?.split('/')
    .pop()
    ?.replace(PointerSlash, '/')
    .replace(PointerTilde, '~')
    .replace(Underscores, ' ');
  return wordOf(leaf);
}
</script>

<template>
  <section v-for="panel in factPanels" :key="panel.label" :aria-label="panel.label" :class="PanelClass">
    <h2 class="text-lg font-semibold">{{ panel.label }}</h2>
    <dl class="mt-3 grid grid-cols-[repeat(auto-fill,minmax(8rem,1fr))] gap-x-4 gap-y-4 text-sm">
      <div v-for="fact in panel.facts" :key="fact.label" class="min-w-0">
        <dt class="text-xs text-muted-foreground">{{ fact.label }}</dt>
        <dd class="mt-0.5 font-medium break-words">{{ fact.value }}</dd>
      </div>
    </dl>
  </section>
  <section
    v-for="group in featureGroups"
    :key="group.label"
    :aria-label="`Features: ${group.label.toLowerCase()}`"
    :class="PanelClass"
    v-bind="{ 'data-listing-features': group.items.length }"
  >
    <h2 class="text-lg font-semibold">{{ group.label }}</h2>
    <ul class="mt-3 flex flex-wrap gap-1.5 text-sm">
      <li v-for="item in group.items" :key="item" class="rounded-full border border-border px-2.5 py-0.5">
        {{ item }}
      </li>
    </ul>
  </section>
  <section v-if="description?.trim()" aria-label="Description" :class="WidePanelClass">
    <h2 class="text-lg font-semibold">Description</h2>
    <p class="mt-2 max-w-prose text-base wrap-anywhere whitespace-pre-line">{{ description }}</p>
  </section>
  <details
    v-if="flags.length || unknown.length"
    class="col-span-full min-w-0 rounded-2xl border border-border bg-card text-sm"
  >
    <summary class="cursor-pointer rounded-2xl px-5 py-3 font-semibold">Source values needing review</summary>
    <div class="flex flex-col gap-3 border-t border-border p-5">
      <ul v-if="flags.length" class="list-disc space-y-1 pl-4">
        <li v-for="flag in flags" :key="flag">{{ flag }}</li>
      </ul>
      <dl v-if="unknown.length" class="grid gap-x-4 gap-y-2 sm:grid-cols-[minmax(0,11rem)_minmax(0,1fr)]">
        <template v-for="(item, index) in unknown" :key="index">
          <dt class="break-words text-muted-foreground">{{ sourceLabel(item.sourcePath) }}</dt>
          <dd class="min-w-0 break-words">{{ item.raw }}</dd>
        </template>
      </dl>
    </div>
  </details>
</template>
