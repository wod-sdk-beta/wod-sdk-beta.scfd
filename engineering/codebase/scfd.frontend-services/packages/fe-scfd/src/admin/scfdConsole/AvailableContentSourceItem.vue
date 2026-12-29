<script setup lang="ts">
import { InertPill, InertPillVariant } from '@wod-sdk-beta/fe/presentation/display';
import { CoarseHitArea, FocusRing } from '@wod-sdk-beta/fe/foundation/styles';
import { computed, ref } from 'vue';
import { Button } from '@wod-sdk-beta/fe/presentation/actions';
import { Tooltip } from '@wod-sdk-beta/fe/presentation/overlays';
import {
  type CatalogContentSourceModel,
  CatalogStatus,
  PlatformInstanceType,
  ScfdScopeConstants,
} from '../../contracts';

import { codeToWords } from '../../to-extract/foundation/formatters/Text';
import { catalogChannelsText, catalogHostsText, catalogOffText, CatalogKinds } from './AvailableContentSourceWords';

import { consoleTexts } from './ConsoleLanguage';
import ConsoleLink from './ConsoleLink.vue';
import { useScfdConsole } from './ScfdConsole';

import ContentSourceIcon from './ContentSourceIcon.vue';
import { GalleryView } from './ContentSourceWords';
import { PlaceKind } from './PlaceKind';

/** One registered source this instance has not turned on, as a card or a row, with **Turn on**. */
defineOptions({ name: 'AvailableContentSourceItem' });
const props = withDefaults(defineProps<{ entry: CatalogContentSourceModel; view?: GalleryView }>(), {
  view: GalleryView.Cards,
});
const session = useScfdConsole();
const texts = computed(() => consoleTexts().sources.available);
const { pending } = session;
const turning = ref(false);
const isRow = computed(() => props.view === GalleryView.Rows);
const canTurnOn = computed(() => session.canOperate.value && session.can(ScfdScopeConstants.contentSourcesManage));
const platformInstanceType = computed(() => props.entry.hosts[0]?.platformInstanceType ?? PlatformInstanceType.Other);
const kind = computed(
  () => CatalogKinds.find((item) => item.kind === props.entry.type)?.pill ?? codeToWords(props.entry.type),
);
const isOff = computed(() => props.entry.status === CatalogStatus.Off);

async function turnOn() {
  if (!canTurnOn.value || pending.value) return;
  turning.value = true;
  try {
    await session.setCatalogContentSourceTurnedOn(props.entry.key, true);
  } finally {
    turning.value = false;
  }
}
</script>

<template>
  <component
    :is="isRow ? 'li' : 'article'"
    class="grid min-w-0 grid-cols-[auto_minmax(0,1fr)] gap-x-3 gap-y-3"
    :class="
      isRow
        ? 'min-h-14 items-center border-t border-border px-4 py-3 first:border-t-0 sm:grid-cols-[auto_minmax(0,1fr)_auto]'
        : 'content-start rounded-2xl border border-border bg-card p-5'
    "
    :aria-label="props.entry.name"
    :data-state="props.entry.status"
  >
    <ContentSourceIcon :platform-instance-type="platformInstanceType" :size="isRow ? 'sm' : 'md'" decorative />
    <div class="flex min-w-0 flex-col gap-1.5">
      <div class="flex min-w-0 flex-wrap items-center gap-x-2 gap-y-1">
        <h3 class="min-w-0 truncate text-sm font-semibold" :title="props.entry.name">{{ props.entry.name }}</h3>
        <InertPill>{{ kind }}</InertPill>
        <InertPill v-if="isOff" :variant="InertPillVariant.Warning" is-wrapping>
          {{ catalogOffText(props.entry) }}
        </InertPill>
      </div>
      <p v-if="props.entry.description" class="line-clamp-2 text-sm text-muted-foreground">
        {{ props.entry.description }}
      </p>
      <p class="flex min-w-0 flex-wrap items-center gap-x-2 gap-y-0.5 text-xs text-muted-foreground">
        <span v-if="catalogHostsText(props.entry)" class="min-w-0 truncate" :title="catalogHostsText(props.entry)">
          {{ catalogHostsText(props.entry) }}
        </span>
        <span v-if="catalogHostsText(props.entry)" aria-hidden="true">·</span>
        <span class="shrink-0 tabular-nums">{{ catalogChannelsText(props.entry) }}</span>
      </p>
      <ul
        v-if="isOff && props.entry.contentSources.length"
        class="flex flex-wrap items-center gap-x-3 gap-y-2 text-xs [--coarse-hit-gap-y:8px]"
        :aria-label="texts.itsSources"
        v-bind="{ 'data-touch-change': 'dense' }"
      >
        <li v-for="source in props.entry.contentSources" :key="source.contentSourceId" class="min-w-0">
          <ConsoleLink
            :to="{ kind: PlaceKind.Source, id: source.contentSourceId }"
            class="font-medium text-primary underline-offset-2 hover:underline"
            :class="['relative', CoarseHitArea.After]"
          >
            {{ source.name }}
          </ConsoleLink>
        </li>
      </ul>
    </div>
    <div class="col-span-full flex" :class="isRow ? 'sm:col-span-1 sm:justify-end' : 'mt-auto'">
      <Tooltip :content="texts.turnOnDenied" :is-disabled="canTurnOn" :open-delay="200">
        <span
          :tabindex="canTurnOn ? undefined : 0"
          class="max-sm:w-full phone:[&>button]:min-h-11 max-sm:[&>button]:w-full rounded-md"
          :class="FocusRing.Flush"
        >
          <Button
            v-bind="{ 'aria-label': texts.turnOnName(props.entry.name) }"
            :is-disabled="!canTurnOn || pending"
            :is-loading="turning"
            @click="turnOn"
          >
            {{ texts.turnOn }}
          </Button>
        </span>
      </Tooltip>
    </div>
  </component>
</template>
