<script setup lang="ts">
import { computed, ref, shallowRef, useTemplateRef, watch } from 'vue';
import { useResizeObserver } from '@wod-sdk-beta/fe/foundation/observers';
import { Button, ButtonVariant } from '@wod-sdk-beta/fe/presentation/actions';
import {
  EmptyState,
  TabsGroup,
  TabsGroupList,
  TabsGroupPanel,
  TabsGroupTab,
} from '@wod-sdk-beta/fe/presentation/display';
import { LockedHeadLayout } from '@wod-sdk-beta/fe/presentation/layout';
import BackLink from './BackLink.vue';
import PostSourceRunsTab from './PostSourceRunsTab.vue';
import PostSourceHeader from './PostSourceHeader.vue';
import PostSourceOverviewTab from './PostSourceOverviewTab.vue';
import PostSourcePipelinesTab from './PostSourcePipelinesTab.vue';
import PostSourcePostsTab from './PostSourcePostsTab.vue';
import PostSourceProcessedTab from './PostSourceProcessedTab.vue';
import PostSourceSettingsTab from './PostSourceSettingsTab.vue';
import { useScfdConsole } from './ScfdConsole';
import {
  PostSourceFilterBarAttribute,
  PostSourceFilterHeightVar,
  PostSourceTabsHeightVar,
  postSourceBodyClass,
  postSourceHeadClass,
  postSourceLayoutClass,
  postSourcePageClass,
  postSourceRegionClass,
  postSourceTabsHeadClass,
} from './PostSourceHeadStyles';
import { scrollEdgeMask, useScrollEdges } from './UseScrollEdges';
import { GalleryView } from './PostSourceWords';
import { PlatformInstanceType } from '../../contracts';
import { ReadState } from './ReadState';
import { PostSourceTab } from './PostSourceTab';
import { PlaceKind } from './PlaceKind';

/** One source on its own page: the header card over its Overview, Posts, Processed, Runs and Settings tabs. */
defineOptions({ name: 'PostSourcePanel' });
const props = withDefaults(
  defineProps<{
    postSourceId: string;
    tab?: PostSourceTab;
    view?: GalleryView;
    /** The UTC day the Runs tab filters by. */
    day?: string;
  }>(),
  { tab: PostSourceTab.Overview, view: GalleryView.Rows, day: undefined },
);
const session = useScfdConsole();
const { overviewState, navigation, canOperate, can } = session;

const source = computed(() => session.overviewOf(props.postSourceId));
/** A source its catalog entry turned off is registered but left out of the overview, so its page names that. */
const turnedOff = computed(() => {
  const registered = session.postSourceOf(props.postSourceId);
  return registered?.isTurnedOn === false ? registered : undefined;
});
const canSet = computed(() => canOperate.value && (can('pipelines:manage') || can('sources:manage')));
const tabs = computed(() => [
  { value: PostSourceTab.Overview, label: 'Overview' },
  { value: PostSourceTab.Posts, label: 'Posts' },
  ...(session.canReadProcessed.value ? [{ value: PostSourceTab.Processed, label: 'Processed' }] : []),
  ...(source.value?.platformInstanceType === PlatformInstanceType.Instagram || session.client.value?.pipelineStages
    ? [{ value: PostSourceTab.Pipelines, label: 'Pipelines' }]
    : []),
  { value: PostSourceTab.Runs, label: 'Runs' },
  ...(canSet.value ? [{ value: PostSourceTab.Settings, label: 'Settings' }] : []),
]);

const list = ref<InstanceType<typeof TabsGroupList> | null>(null);
const listElement = computed(() => list.value?.el ?? null);
const edges = useScrollEdges(listElement);
const edgeFade = computed(() => scrollEdgeMask({ left: edges.left.value, right: edges.right.value }));
const tabKeys = computed(() => tabs.value.map((entry) => entry.value).join());

/** Centers the open tab in the strip by setting the strip's own `scrollLeft`, so the page never scrolls. */
function revealOpenTab() {
  const strip = listElement.value;
  const tab = strip?.querySelector<HTMLElement>('[role="tab"][aria-selected="true"]');
  if (!strip || !tab) return;
  const room = Math.max(0, strip.scrollWidth - strip.clientWidth);
  const centered = Math.round(tab.offsetLeft - (strip.clientWidth - tab.offsetWidth) / 2);
  const next = Math.min(room, Math.max(0, centered));
  if (next !== strip.scrollLeft) strip.scrollLeft = next;
}
watch([listElement, () => props.tab, tabKeys], revealOpenTab, { flush: 'post', immediate: true });
// Centre it again when the strip changes width (a turned phone, a scrollbar): the mount-time offset went stale.
useResizeObserver(listElement, revealOpenTab);

/** Sets the drawn heights of the tab row and the open tab's filter bar as variables; a part with no box sets none. */
const tabRow = useTemplateRef<HTMLElement>('tab-row');
const region = useTemplateRef<InstanceType<typeof TabsGroupPanel>>('region');
const regionElement = computed(() => (region.value?.el as HTMLElement | null | undefined) ?? null);
const filterBar = shallowRef<HTMLElement | null>(null);
const tabRowHeight = ref(0);
const filterHeight = ref(0);
useResizeObserver(tabRow, (entry) => (tabRowHeight.value = entry.target.getBoundingClientRect().height));
useResizeObserver(filterBar, (entry) => (filterHeight.value = entry.target.getBoundingClientRect().height));
watch(
  [regionElement, () => props.tab],
  () =>
    (filterBar.value = regionElement.value?.querySelector<HTMLElement>(`[${PostSourceFilterBarAttribute}]`) ?? null),
  { flush: 'post', immediate: true },
);
const headOffsets = computed(() => ({
  ...(tabRowHeight.value ? { [PostSourceTabsHeightVar]: `${tabRowHeight.value}px` } : {}),
  ...(filterHeight.value ? { [PostSourceFilterHeightVar]: `${filterHeight.value}px` } : {}),
}));

function choose(value: string) {
  if (value === props.tab) return;
  const tab = value as PostSourceTab;
  navigation.value?.go({
    kind: PlaceKind.Source,
    id: props.postSourceId,
    ...(tab === PostSourceTab.Overview ? {} : { tab }),
  });
}
</script>

<template>
  <TabsGroup
    v-if="source"
    :model-value="props.tab"
    activation-mode="manual"
    :class="postSourcePageClass"
    :style="headOffsets"
    v-bind="{ 'data-source-page': '' }"
    @update:model-value="choose"
  >
    <LockedHeadLayout
      :class="postSourceLayoutClass"
      :head-class="postSourceHeadClass"
      :body-class="postSourceBodyClass"
    >
      <template #head>
        <div
          v-if="overviewState === ReadState.Stale"
          class="flex flex-wrap items-center gap-3 text-sm text-muted-foreground"
          role="status"
        >
          <p>Showing the last source details. The latest refresh failed.</p>
          <Button :variant="ButtonVariant.Outline" @click="session.refresh">Retry source</Button>
        </div>
        <PostSourceHeader :source="source" />
        <div ref="tab-row" class="min-w-0" :class="postSourceTabsHeadClass" v-bind="{ 'data-source-tab-row': '' }">
          <TabsGroupList
            ref="list"
            v-bind="{ 'aria-label': 'Source sections' }"
            class="relative flex w-full max-w-full overflow-x-auto overflow-y-hidden [scrollbar-width:none] [&::-webkit-scrollbar]:hidden"
            :style="{ maskImage: edgeFade }"
          >
            <TabsGroupTab
              v-for="entry in tabs"
              :key="entry.value"
              :value="entry.value"
              class="shrink-0 whitespace-nowrap phone:text-xs"
            >
              {{ entry.label }}
            </TabsGroupTab>
          </TabsGroupList>
        </div>
      </template>
      <TabsGroupPanel
        ref="region"
        :value="props.tab"
        :class="postSourceRegionClass"
        v-bind="{ 'data-source-region': '' }"
      >
        <PostSourceOverviewTab v-if="props.tab === PostSourceTab.Overview" :source="source" />
        <PostSourcePostsTab v-else-if="props.tab === PostSourceTab.Posts" :source="source" :view="props.view" />
        <PostSourceProcessedTab v-else-if="props.tab === PostSourceTab.Processed" :source="source" />
        <PostSourcePipelinesTab v-else-if="props.tab === PostSourceTab.Pipelines" :source="source" />
        <PostSourceRunsTab v-else-if="props.tab === PostSourceTab.Runs" :source="source" :day="props.day" />
        <PostSourceSettingsTab v-else-if="props.tab === PostSourceTab.Settings && canSet" :source="source" />
        <div v-else class="rounded-2xl border border-border bg-card p-2">
          <EmptyState
            title="Settings are for operators"
            description="An SCFD operator changes how a source is collected."
          />
        </div>
      </TabsGroupPanel>
    </LockedHeadLayout>
  </TabsGroup>
  <p v-else-if="overviewState === ReadState.Loading" class="text-sm text-muted-foreground" role="status">
    Loading the source…
  </p>
  <div
    v-else-if="overviewState === ReadState.Unavailable || overviewState === ReadState.Stale"
    class="rounded-2xl border border-border bg-card p-4"
    role="status"
  >
    <p class="mb-3 text-sm">Could not load this source.</p>
    <Button :variant="ButtonVariant.Outline" @click="session.refresh">Retry source</Button>
  </div>
  <div v-else-if="turnedOff" class="rounded-2xl border border-border bg-card p-2">
    <EmptyState
      title="This source is turned off"
      description="Its entry is turned off on this instance, so it collects nothing. Its posts, runs and settings stay, and Available can turn it back on."
    >
      <template v-if="canOperate" #actions>
        <BackLink :to="{ kind: PlaceKind.Available }" label="Available" />
      </template>
    </EmptyState>
  </div>
  <div v-else class="rounded-2xl border border-border bg-card p-2">
    <EmptyState title="Source not found" description="This source is not among the sources you can see.">
      <template #actions>
        <BackLink :to="{ kind: PlaceKind.Sources }" label="All sources" />
      </template>
    </EmptyState>
  </div>
</template>
