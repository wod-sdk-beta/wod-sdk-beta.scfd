<script setup lang="ts">
import { InertPill, InertPillVariant } from '@wod-sdk-beta/fe/presentation/display';
import { Tooltip } from '@wod-sdk-beta/fe/presentation/overlays';
import { type ContentSourceOverviewModel, ContentSourceOverviewState } from '../../contracts';

import ConsoleLink from './ConsoleLink.vue';
import LastPostFollowUpCapturePill from './LastPostFollowUpCapturePill.vue';
import NewPostsBars from './NewPostsBars.vue';
import ContentSourceIcon from './ContentSourceIcon.vue';
import ContentSourceMethodIcon from './ContentSourceMethodIcon.vue';
import { contentSourceStateLabel, platformInstanceTypeLabel } from './ContentSourcePresentation';

import { addressOf, readMethodOf } from './ContentSourceWords';
import { Size } from '@wod-sdk-beta/fe/foundation/styles';
import { PlaceKind } from './PlaceKind';

/** A source at a glance, as Wheelhouse draws a product; the whole card opens the source through its name's link. */
defineOptions({ name: 'ContentSourceCard' });
const props = defineProps<{ source: ContentSourceOverviewModel; trendMax?: number }>();
</script>

<template>
  <article
    class="relative flex min-w-0 flex-col gap-2.5 rounded-2xl border border-border bg-card p-5 transition-[border-color,box-shadow] duration-150 hover:border-primary/40 hover:shadow-sm has-[a:focus-visible]:outline-2 has-[a:focus-visible]:outline-offset-2 has-[a:focus-visible]:outline-ring motion-reduce:transition-none"
    :aria-label="props.source.name"
  >
    <div class="flex min-w-0 items-center gap-3">
      <ContentSourceIcon
        :platform-instance-type="props.source.platformInstanceType"
        :read-method="props.source.readMethod"
        :favicon-url="props.source.faviconUrl"
        :size="Size.Md"
        decorative
      />
      <Tooltip :content="props.source.name" :open-delay="200">
        <ConsoleLink
          :to="{ kind: PlaceKind.Source, id: props.source.contentSourceId }"
          class="min-w-0 flex-1 truncate text-sm font-semibold outline-none after:absolute after:inset-0 after:rounded-2xl after:content-['']"
        >
          {{ props.source.name }}
        </ConsoleLink>
      </Tooltip>
      <InertPill
        :variant="
          props.source.status === ContentSourceOverviewState.NeedsAttention
            ? InertPillVariant.Warning
            : InertPillVariant.Neutral
        "
      >
        {{ contentSourceStateLabel(props.source).toLowerCase() }}
      </InertPill>
    </div>
    <div class="flex min-w-0 flex-wrap items-center gap-2 text-xs text-muted-foreground">
      <span class="inline-flex items-center gap-1">
        <ContentSourceMethodIcon :method="readMethodOf(props.source.platformInstanceType)" />
        {{ platformInstanceTypeLabel(props.source.platformInstanceType) }}
      </span>
      <span v-if="addressOf(props.source.url) !== props.source.name" class="min-w-0 truncate">
        {{ addressOf(props.source.url) }}
      </span>
    </div>
    <div class="mt-auto flex min-w-0 flex-wrap items-end gap-x-3 gap-y-2 pt-1">
      <LastPostFollowUpCapturePill
        :collection="props.source.lastPostFollowUpCapture"
        :content-source-id="props.source.contentSourceId"
      />
      <span class="ms-auto flex min-w-12 max-w-36 flex-1 justify-end">
        <NewPostsBars :values="props.source.newPostsDaily" :max="props.trendMax" fill />
      </span>
    </div>
  </article>
</template>
