<script setup lang="ts">
import { computed } from 'vue';
import { FocusRing, Size } from '@wod-sdk-beta/fe/foundation/styles';
import { Tooltip } from '@wod-sdk-beta/fe/presentation/overlays';
import { type ContentSourceOverviewModel, PlatformInstanceType } from '../../contracts';
import ContentSourceAvatar from './ContentSourceAvatar.vue';
import ContentSourceHeaderHealth from './ContentSourceHeaderHealth.vue';
import ContentSourceHeaderReading from './ContentSourceHeaderReading.vue';
import ContentSourceHeaderRun from './ContentSourceHeaderRun.vue';
import { formatNumber } from '../../to-extract/foundation/i18n/NumberFormatters';
import { consoleNow } from './ConsoleClock';
import { consoleLocale, consoleTexts } from './ConsoleLanguage';
import { ReadMethod, readMethodOf } from './ContentSourceWords';
import NewPostsBars from './NewPostsBars.vue';
import PillIcon from './PillIcon.vue';
import { Glyph } from './PostGlyphs';
import { useScfdConsole } from './ScfdConsole';
import { webUrlOf } from './WebAddresses';

/** The source page's header strip: avatar, name and state, the 7-day trend, the last collection and the run control. */
defineOptions({ name: 'ContentSourceHeader' });
const props = defineProps<{ source: ContentSourceOverviewModel }>();
const session = useScfdConsole();
const texts = computed(() => consoleTexts().sources.header);
const now = computed(consoleNow);
/** The drawn size of ContentSourceAvatar's `md` tile (`size-10`); the trend's bars take it as their height. */
const AvatarSize = 40;

const publisher = computed(() => session.publisherOf(props.source.contentPublisherId));
const publisherName = computed(() => publisher.value?.name ?? '');
/** A publisher carries no picture of its own: its brand is the stored favicon of a website among its sources. */
const brandFavicon = computed(() => {
  const contentPublisherId = props.source.contentPublisherId;
  if (!contentPublisherId) return undefined;
  return session.overviews.value.find(
    (item) =>
      item.contentPublisherId === contentPublisherId &&
      item.platformInstanceType === PlatformInstanceType.Other &&
      item.faviconUrl,
  )?.faviconUrl;
});
const weekTrend = computed(() => props.source.newPostsDaily.slice(-7));
const weekTotal = computed(() =>
  formatNumber(
    weekTrend.value.reduce((sum, value) => sum + value, 0),
    consoleLocale(),
  ),
);
const method = computed(() => readMethodOf(props.source.platformInstanceType));
const openLabel = computed(() => (method.value === ReadMethod.Site ? texts.value.openSite : texts.value.openSource));
const site = computed(() => {
  const url = webUrlOf(props.source.url);
  return url && props.source.platformInstanceType === PlatformInstanceType.Other ? new URL('/', url).href : url;
});
</script>

<template>
  <header class="@container/source rounded-2xl border border-border bg-card" :aria-label="texts.label">
    <div
      class="grid min-w-0 grid-cols-[minmax(0,1fr)_auto] @max-[24rem]/source:grid-cols-[auto_minmax(0,1fr)] items-center gap-x-3 gap-y-2 p-4 @max-[20rem]/source:p-3 @min-[30rem]/source:p-6 @min-[34rem]/source:py-4 @min-[34rem]/source:grid-cols-[minmax(0,auto)_minmax(0,1fr)_auto] @min-[34rem]/source:gap-x-8 @min-[48rem]/source:grid-cols-[minmax(0,auto)_auto_minmax(0,1fr)_auto] @min-[48rem]/source:gap-x-4"
    >
      <div class="col-start-1 row-start-1 flex min-w-0 items-center gap-3 @max-[24rem]/source:col-span-2">
        <Tooltip v-if="site" :content="openLabel" :open-delay="200">
          <a
            :href="site"
            target="_blank"
            rel="noopener noreferrer"
            :aria-label="openLabel"
            class="group/avatar relative inline-flex shrink-0 rounded-xl after:absolute after:-inset-1 after:content-['']"
            :class="FocusRing.Default"
            v-bind="{ 'data-source-home': '' }"
          >
            <ContentSourceAvatar
              :platform-instance-type="props.source.platformInstanceType"
              :favicon-url="props.source.faviconUrl"
              :brand-favicon-url="brandFavicon"
              :name="publisherName || props.source.name"
              :size="Size.Md"
            >
              <span
                class="absolute inset-0 flex items-center justify-center bg-primary/80 text-primary-foreground opacity-0 transition-opacity group-hover/avatar:opacity-100 group-focus-visible/avatar:opacity-100"
                v-bind="{ 'data-source-home-overlay': '' }"
              >
                <PillIcon :name="Glyph.External" :size="16" />
              </span>
            </ContentSourceAvatar>
          </a>
        </Tooltip>
        <ContentSourceAvatar
          v-else
          :platform-instance-type="props.source.platformInstanceType"
          :favicon-url="props.source.faviconUrl"
          :brand-favicon-url="brandFavicon"
          :name="publisherName || props.source.name"
          :size="Size.Md"
        />
        <div class="flex min-w-0 flex-1 flex-col">
          <h1 class="truncate text-lg leading-6 font-semibold tracking-tight" :title="props.source.name">
            {{ props.source.name }}
          </h1>
          <ContentSourceHeaderHealth :source="props.source" :now="now" />
        </div>
      </div>
      <div
        v-if="weekTrend.length"
        class="col-start-1 row-start-2 flex shrink-0 items-center gap-2 self-end justify-self-start @max-[14rem]/source:hidden @min-[34rem]/source:col-start-2 @min-[34rem]/source:row-start-1 @min-[34rem]/source:self-center @min-[48rem]/source:col-start-2 @min-[48rem]/source:row-start-1 @min-[48rem]/source:ms-4 @min-[48rem]/source:self-center"
        v-bind="{ 'data-source-trend': '' }"
      >
        <NewPostsBars :values="weekTrend" :height="AvatarSize" />
        <span class="flex flex-col whitespace-nowrap" aria-hidden="true" v-bind="{ 'data-source-trend-label': '' }">
          <span class="text-sm font-semibold tabular-nums">{{ weekTotal }}</span>
          <!-- The narrowest phone has no room for the words beside the run button; the bars say them too. -->
          <span class="text-xs text-muted-foreground @max-[20rem]/source:hidden">{{ texts.lastWeek }}</span>
        </span>
      </div>
      <div
        class="col-start-2 row-start-1 row-span-2 flex max-w-44 @min-[38rem]/source:max-w-56 min-w-[148px] flex-col items-stretch gap-2 @max-[24rem]/source:row-start-2 @max-[24rem]/source:row-span-1 @max-[24rem]/source:max-w-full @max-[24rem]/source:justify-self-end @max-[20rem]/source:min-w-[120px] @min-[34rem]/source:col-start-3 @min-[34rem]/source:row-start-1 @min-[34rem]/source:row-span-1 @min-[48rem]/source:col-start-4 @min-[48rem]/source:row-span-1 @min-[48rem]/source:row-start-1 @min-[48rem]/source:max-w-none @min-[48rem]/source:min-w-0 @min-[48rem]/source:flex-row"
        v-bind="{ 'data-source-strip': '' }"
      >
        <ContentSourceHeaderReading :source="props.source" :now="now" />
        <ContentSourceHeaderRun :source="props.source" :now="now" />
      </div>
    </div>
  </header>
</template>
