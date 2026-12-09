<script setup lang="ts">
import { InertPill, InertPillVariant } from '@wow-two-beta/fe/presentation/display';
import { Tooltip } from '@wow-two-beta/fe/presentation/overlays';
import { type PostSourceOverviewModel, PostSourceOverviewState } from '../../contracts';

import ConsoleLink from './ConsoleLink.vue';
import LastPostFollowUpCapturePill from './LastPostFollowUpCapturePill.vue';
import NewPostsBars from './NewPostsBars.vue';
import PostSourceIcon from './PostSourceIcon.vue';
import PostSourceMethodIcon from './PostSourceMethodIcon.vue';
import { postSourceStateLabel, postSourceTypeLabel } from './PostSourcePresentation';

import { addressOf, readMethodOf } from './PostSourceWords';
import { Size } from '@wow-two-beta/fe/foundation/styles';
import { PlaceKind } from './PlaceKind';

/**
 * A source at a glance, as Wheelhouse draws a product: how it is read, its name and state, one pill for the last
 * collection — when it ran and what it found — and the 14-day chart of new posts at the bottom right. The whole card
 * opens the source through its name's stretched link.
 */
defineOptions({ name: 'PostSourceCard' });
const props = defineProps<{ source: PostSourceOverviewModel; trendMax?: number }>();
</script>

<template>
  <article
    class="relative flex min-w-0 flex-col gap-2.5 rounded-2xl border border-border bg-card p-5 transition-[border-color,box-shadow] duration-150 hover:border-primary/40 hover:shadow-sm has-[a:focus-visible]:outline-2 has-[a:focus-visible]:outline-offset-2 has-[a:focus-visible]:outline-ring motion-reduce:transition-none"
    :aria-label="props.source.name"
  >
    <div class="flex min-w-0 items-center gap-3">
      <PostSourceIcon
        :type="props.source.type"
        :read-method="props.source.readMethod"
        :favicon-url="props.source.faviconUrl"
        :size="Size.Md"
        decorative
      />
      <Tooltip :content="props.source.name" :open-delay="200">
        <ConsoleLink
          :to="{ kind: PlaceKind.Source, id: props.source.postSourceId }"
          class="min-w-0 flex-1 truncate text-sm font-semibold outline-none after:absolute after:inset-0 after:rounded-2xl after:content-['']"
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
    </div>
    <div class="flex min-w-0 flex-wrap items-center gap-2 text-xs text-muted-foreground">
      <span class="inline-flex items-center gap-1">
        <PostSourceMethodIcon :method="readMethodOf(props.source.type)" />
        {{ postSourceTypeLabel(props.source.type) }}
      </span>
      <span v-if="addressOf(props.source.url) !== props.source.name" class="min-w-0 truncate">
        {{ addressOf(props.source.url) }}
      </span>
    </div>
    <div class="mt-auto flex min-w-0 flex-wrap items-end gap-x-3 gap-y-2 pt-1">
      <LastPostFollowUpCapturePill
        :collection="props.source.lastPostFollowUpCapture"
        :post-source-id="props.source.postSourceId"
      />
      <span class="ms-auto flex min-w-12 max-w-36 flex-1 justify-end">
        <NewPostsBars :values="props.source.newPostsDaily" :max="props.trendMax" fill />
      </span>
    </div>
  </article>
</template>
