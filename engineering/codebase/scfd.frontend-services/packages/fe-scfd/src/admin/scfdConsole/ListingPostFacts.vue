<script setup lang="ts">
import { computed } from 'vue';
import { ListingBuildYearRoleType, type ListingProjection } from '../../contracts';
import { consoleLocale, consoleTexts } from './ConsoleLanguage';
import { areaOf, floorOf, listingWordOf, textOf, yearOf } from './ListingWords';
import { formatNumber } from '../../to-extract/foundation/i18n/NumberFormatters';

/** A JSON pointer escape for a slash. @internal */
const PointerSlash = /~1/g;

/** A JSON pointer escape for a tilde. @internal */
const PointerTilde = /~0/g;

/** Every underscore. @internal */
const Underscores = /_/g;

/** The places a feature is found, in the order their panels stand. @internal */
const FeatureScopes = ['unit', 'building', 'complex', 'nearby'] as const;

/** A listing's parsed facts as separate panels, one per feature group, with no wrapper for the page's grid. */
defineOptions({ name: 'ListingPostFacts' });
const props = defineProps<{ listing: ListingProjection; description?: string }>();

const PanelClass = 'min-w-0 rounded-2xl border border-border bg-card p-5';
const WidePanelClass = `${PanelClass} col-span-full`;

const texts = computed(() => consoleTexts().subjects.page);
const words = computed(() => consoleTexts().subjects.listing);

type Fact = { key: string; label: string; value?: string };
function present(facts: Fact[]) {
  return facts.filter((item) => !!item.value);
}

/** The entries of a stored list; a value that is not a list has none, and its null entries are dropped. */
function entriesOf<Entry>(list: readonly Entry[] | undefined): Entry[] {
  return Array.isArray(list) ? list.filter((entry) => entry != null) : [];
}

const buildYearLabel = computed(() => {
  const { labels } = texts.value;
  switch (props.listing.property.buildYear?.roleType) {
    case ListingBuildYearRoleType.BuiltOrHandover:
      return labels.builtOrHandover;
    case ListingBuildYearRoleType.Handover:
      return labels.handover;
    default:
      return labels.yearBuilt;
  }
});
/** What the unit is and how big: its kind, rooms, floor, areas and layout. */
const propertyFacts = computed(() => {
  const { unit, property } = props.listing;
  const { labels } = texts.value;
  const { propertyTypes, marketSegments, layouts, roomConnectivity, bathrooms: arrangements, height } = words.value;
  const bathrooms = textOf(unit.bathroomsMin);
  const ceiling = unit.ceilingHeightM;
  const ceilingHeight = typeof ceiling === 'number' ? formatNumber(ceiling, consoleLocale()) : textOf(ceiling);
  return present([
    { key: 'property', label: labels.property, value: listingWordOf(property.type, propertyTypes) },
    { key: 'market', label: labels.market, value: listingWordOf(property.marketSegmentType, marketSegments) },
    { key: 'rooms', label: labels.rooms, value: textOf(unit.rooms) },
    { key: 'floor', label: labels.floor, value: floorOf(unit.floor, unit.buildingFloors) },
    { key: 'totalArea', label: labels.totalArea, value: areaOf(unit.totalAreaM2) },
    { key: 'livingArea', label: labels.livingArea, value: areaOf(unit.livingAreaM2) },
    { key: 'kitchenArea', label: labels.kitchenArea, value: areaOf(unit.kitchenAreaM2) },
    { key: 'lotArea', label: labels.lotArea, value: areaOf(unit.lotAreaM2) },
    {
      key: 'layout',
      label: labels.layout,
      value: [listingWordOf(unit.layoutType, layouts), listingWordOf(unit.roomConnectivityType, roomConnectivity)]
        .filter(Boolean)
        .join(' · '),
    },
    {
      key: 'bathroom',
      label: labels.bathroom,
      value: bathrooms ? `${bathrooms}+` : listingWordOf(unit.bathroomArrangementType, arrangements),
    },
    { key: 'ceilingHeight', label: labels.ceilingHeight, value: ceilingHeight && height(ceilingHeight) },
  ]);
});
/** How it is built and kept: construction, age, finish, renovation and furnishing. */
const buildingFacts = computed(() => {
  const { unit, property } = props.listing;
  const { labels } = texts.value;
  const { constructions, finishings, renovations, furnishings } = words.value;
  return present([
    { key: 'construction', label: labels.construction, value: listingWordOf(property.constructionType, constructions) },
    { key: 'buildYear', label: buildYearLabel.value, value: yearOf(property.buildYear) },
    { key: 'finish', label: labels.finish, value: listingWordOf(property.finishingType, finishings) },
    { key: 'renovation', label: labels.renovation, value: listingWordOf(property.renovationType, renovations) },
    { key: 'furnishing', label: labels.furnishing, value: listingWordOf(unit.furnishingType, furnishings) },
  ]);
});
const factPanels = computed(() =>
  [
    { key: 'property', label: texts.value.panels.property, facts: propertyFacts.value },
    { key: 'building', label: texts.value.panels.building, facts: buildingFacts.value },
  ].filter((panel) => panel.facts.length),
);

const featureGroups = computed(() =>
  FeatureScopes.map((scope) => ({
    key: scope,
    label: texts.value.scopes[scope],
    items: entriesOf(props.listing.features)
      .filter((feature) => feature.scopeType === scope && feature.isPresent)
      .flatMap((feature) => {
        const word = listingWordOf(feature.code, words.value.features);
        return word ? [{ code: feature.code, word }] : [];
      }),
  })).filter((group) => group.items.length),
);
const flags = computed(() =>
  entriesOf(props.listing.qualityFlags)
    .map(textOf)
    .filter((code) => code !== undefined)
    .map((code) => ({ code, word: listingWordOf(code, words.value.flags) })),
);
const unknown = computed(() => entriesOf(props.listing.unknownValues).filter((item) => typeof item === 'object'));
function sourceLabel(path: unknown) {
  const leaf = textOf(path)
    ?.split('/')
    .pop()
    ?.replace(PointerSlash, '/')
    .replace(PointerTilde, '~')
    .replace(Underscores, ' ');
  // The source's own field name: it is written as words, never translated.
  return listingWordOf(leaf, {});
}
</script>

<template>
  <section v-for="panel in factPanels" :key="panel.key" :aria-label="panel.label" :class="PanelClass">
    <h2 class="text-lg font-semibold">{{ panel.label }}</h2>
    <dl class="mt-3 grid grid-cols-[repeat(auto-fill,minmax(8rem,1fr))] gap-x-4 gap-y-4 text-sm">
      <div v-for="fact in panel.facts" :key="fact.key" class="min-w-0">
        <dt class="text-xs text-muted-foreground">{{ fact.label }}</dt>
        <dd class="mt-0.5 font-medium break-words">{{ fact.value }}</dd>
      </div>
    </dl>
  </section>
  <section
    v-for="group in featureGroups"
    :key="group.key"
    :aria-label="texts.features(group.label.toLocaleLowerCase(consoleLocale()))"
    :class="PanelClass"
    v-bind="{ 'data-listing-features': group.items.length }"
  >
    <h2 class="text-lg font-semibold">{{ group.label }}</h2>
    <ul class="mt-3 flex flex-wrap gap-1.5 text-sm">
      <li v-for="item in group.items" :key="item.code" class="rounded-full border border-border px-2.5 py-0.5">
        {{ item.word }}
      </li>
    </ul>
  </section>
  <section v-if="description?.trim()" :aria-label="texts.description" :class="WidePanelClass">
    <h2 class="text-lg font-semibold">{{ texts.description }}</h2>
    <p class="mt-2 max-w-prose text-base wrap-anywhere whitespace-pre-line">{{ description }}</p>
  </section>
  <details
    v-if="flags.length || unknown.length"
    class="col-span-full min-w-0 rounded-2xl border border-border bg-card text-sm"
  >
    <summary class="cursor-pointer rounded-2xl px-5 py-3 font-semibold">{{ texts.review }}</summary>
    <div class="flex flex-col gap-3 border-t border-border p-5">
      <ul v-if="flags.length" class="list-disc space-y-1 pl-4">
        <li v-for="flag in flags" :key="flag.code">{{ flag.word }}</li>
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
