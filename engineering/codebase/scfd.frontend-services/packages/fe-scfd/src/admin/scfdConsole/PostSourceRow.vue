<script setup lang="ts">
import { InertPill, InertPillVariant } from '@wod-sdk-beta/fe/presentation/display';
import { Tooltip } from '@wod-sdk-beta/fe/presentation/overlays';
import { type PostSourceOverviewModel, PostSourceOverviewState } from '../../contracts';

import ConsoleLink from './ConsoleLink.vue';
import LastPostFollowUpCapturePill from './LastPostFollowUpCapturePill.vue';
import NewPostsBars from './NewPostsBars.vue';
import PostSourceIcon from './PostSourceIcon.vue';
import PostSourceMethodIcon from './PostSourceMethodIcon.vue';
import { postSourceStateLabel, platformInstanceTypeLabel } from './PostSourcePresentation';

import { readMethodOf } from './PostSourceWords';
import { Size } from '@wod-sdk-beta/fe/foundation/styles';
import { PlaceKind } from './PlaceKind';

/** A source in one line of its publisher's list: icon, name, the last-collection pill, its state and trend. */
defineOptions({ name: 'PostSourceRow' });
const props = defineProps<{ source: PostSourceOverviewModel; trendMax?: number }>();
</script>

<template>
  <li
    class="relative grid min-h-14 min-w-0 grid-cols-[auto_minmax(0,1fr)_auto] items-center gap-x-3 gap-y-2 border-t border-border px-4 py-2 transition-colors first:border-t-0 hover:bg-muted/40 has-[a:focus-visible]:outline-2 has-[a:focus-visible]:-outline-offset-2 has-[a:focus-visible]:outline-ring"
    :aria-label="props.source.name"
  >
    <PostSourceIcon
      :platform-instance-type="props.source.platformInstanceType"
      :read-method="props.source.readMethod"
      :favicon-url="props.source.faviconUrl"
      :size="Size.Sm"
      decorative
    />
    <Tooltip :content="props.source.name" :open-delay="200">
      <ConsoleLink
        :to="{ kind: PlaceKind.Source, id: props.source.postSourceId }"
        class="min-w-0 truncate text-sm font-semibold outline-none after:absolute after:inset-0 after:content-['']"
      >
        {{ props.source.name }}
      </ConsoleLink>
    </Tooltip>
    <InertPill
      :variant="
        props.source.status === PostSourceOverviewState.NeedsAttention
          ? InertPillVariant.Warning
          : InertPillVariant.Neutral
      "
    >
      {{ postSourceStateLabel(props.source).toLowerCase() }}
    </InertPill>
    <div class="col-span-full flex min-w-0 flex-wrap items-center gap-x-3 gap-y-2 sm:col-start-2">
      <span class="inline-flex items-center gap-1 text-xs text-muted-foreground">
        <PostSourceMethodIcon :method="readMethodOf(props.source.platformInstanceType)" />
        {{ platformInstanceTypeLabel(props.source.platformInstanceType) }}
      </span>
      <LastPostFollowUpCapturePill
        :collection="props.source.lastPostFollowUpCapture"
        :post-source-id="props.source.postSourceId"
      />
      <span class="ms-auto flex w-28 max-w-full justify-end">
        <NewPostsBars :values="props.source.newPostsDaily" :max="props.trendMax" fill />
      </span>
    </div>
  </li>
</template>
