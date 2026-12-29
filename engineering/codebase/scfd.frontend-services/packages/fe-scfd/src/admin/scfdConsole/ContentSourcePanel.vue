<script setup lang="ts">
import { computed, ref, shallowRef, useTemplateRef, watch } from 'vue';
import { useMutationObserver, useResizeObserver } from '@wod-sdk-beta/fe/foundation/observers';
import {
  EmptyState,
  TabsGroup,
  TabsGroupList,
  TabsGroupPanel,
  TabsGroupTab,
} from '@wod-sdk-beta/fe/presentation/display';
import { LockedHeadLayout } from '@wod-sdk-beta/fe/presentation/layout';
import { ScfdScopeConstants } from '../../contracts';
import BackLink from './BackLink.vue';
import ContentSourceHeader from './ContentSourceHeader.vue';
import { consoleTexts } from './ConsoleLanguage';
import { useScfdConsole } from './ScfdConsole';
import {
  ContentSourceFilterBarAttribute,
  ContentSourceFilterHeightVar,
  ContentSourceTabsHeightVar,
  contentSourceBodyClass,
  contentSourceHeadClass,
  contentSourceLayoutClass,
  contentSourcePageClass,
  contentSourceRegionClass,
  contentSourceTabsHeadClass,
} from './ContentSourceHeadStyles';
import {
  ContentSourceOverviewTab,
  ContentSourcePipelinesTab,
  ContentSourcePostsTab,
  ContentSourceProcessedTab,
  ContentSourceRunsTab,
  ContentSourceSettingsTab,
  ContentSourceViewLoaders,
} from './ContentSourceViews';
import { scrollEdgeMask, useScrollEdges } from '../../to-extract/presentation/layout/scrollArea/UseScrollEdges';
import { GalleryView } from './ContentSourceWords';
import { useViewLoaders } from './LazyView';
import ReadFailure from './ReadFailure.vue';
import { ReadState } from './ReadState';
import { ContentSourceTab } from './ContentSourceTab';
import { PlaceKind } from './PlaceKind';

/** One source on its own page: the header card over its Overview, Posts, Processed, Runs and Settings tabs. */
defineOptions({ name: 'ContentSourcePanel' });
const props = withDefaults(
  defineProps<{
    contentSourceId: string;
    tab?: ContentSourceTab;
    view?: GalleryView;
    /** The UTC day the Runs tab filters by. */
    day?: string;
  }>(),
  { tab: ContentSourceTab.Overview, view: GalleryView.Rows, day: undefined },
);
const session = useScfdConsole();
const texts = computed(() => consoleTexts().sources);
const { overviewState, navigation, canOperate, can } = session;

const source = computed(() => session.overviewOf(props.contentSourceId));
/** A source its catalog entry turned off is registered but left out of the overview, so its page names that. */
const turnedOff = computed(() => {
  const registered = session.contentSourceOf(props.contentSourceId);
  return registered?.isTurnedOn === false ? registered : undefined;
});
const canSet = computed(
  () => canOperate.value && (can(ScfdScopeConstants.pipelinesManage) || can(ScfdScopeConstants.contentSourcesManage)),
);
const tabs = computed(() =>
  [
    ContentSourceTab.Overview,
    ContentSourceTab.Posts,
    ContentSourceTab.Processed,
    ContentSourceTab.Pipelines,
    ContentSourceTab.Runs,
    ...(canSet.value ? [ContentSourceTab.Settings] : []),
  ].map((value) => ({ value, label: texts.value.page.tabs[value] })),
);
useViewLoaders(ContentSourceViewLoaders[props.tab], () =>
  tabs.value.map(({ value }) => ContentSourceViewLoaders[value]),
);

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
function findFilterBar() {
  filterBar.value = regionElement.value?.querySelector<HTMLElement>(`[${ContentSourceFilterBarAttribute}]`) ?? null;
}
watch(regionElement, findFilterBar, { flush: 'post', immediate: true });
// The region's one child is the open tab, which takes its place once its code is here.
useMutationObserver(regionElement, findFilterBar);
const headOffsets = computed(() => ({
  ...(tabRowHeight.value ? { [ContentSourceTabsHeightVar]: `${tabRowHeight.value}px` } : {}),
  ...(filterHeight.value ? { [ContentSourceFilterHeightVar]: `${filterHeight.value}px` } : {}),
}));

function choose(value: string) {
  if (value === props.tab) return;
  const tab = value as ContentSourceTab;
  navigation.value?.go({
    kind: PlaceKind.Source,
    id: props.contentSourceId,
    ...(tab === ContentSourceTab.Overview ? {} : { tab }),
  });
}
</script>

<template>
  <TabsGroup
    v-if="source"
    :model-value="props.tab"
    activation-mode="manual"
    :class="contentSourcePageClass"
    :style="headOffsets"
    v-bind="{ 'data-source-page': '' }"
    @update:model-value="choose"
  >
    <LockedHeadLayout
      :class="contentSourceLayoutClass"
      :head-class="contentSourceHeadClass"
      :body-class="contentSourceBodyClass"
    >
      <template #head>
        <ReadFailure :what="texts.read.source" :state="overviewState" :retry="session.refresh" />
        <ContentSourceHeader :source="source" />
        <div ref="tab-row" class="min-w-0" :class="contentSourceTabsHeadClass" v-bind="{ 'data-source-tab-row': '' }">
          <TabsGroupList
            ref="list"
            v-bind="{ 'aria-label': texts.page.tabList }"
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
        :class="contentSourceRegionClass"
        v-bind="{ 'data-source-region': '' }"
      >
        <ContentSourceOverviewTab v-if="props.tab === ContentSourceTab.Overview" :source="source" />
        <ContentSourcePostsTab v-else-if="props.tab === ContentSourceTab.Posts" :source="source" :view="props.view" />
        <ContentSourceProcessedTab v-else-if="props.tab === ContentSourceTab.Processed" :source="source" />
        <ContentSourcePipelinesTab v-else-if="props.tab === ContentSourceTab.Pipelines" :source="source" />
        <ContentSourceRunsTab v-else-if="props.tab === ContentSourceTab.Runs" :source="source" :day="props.day" />
        <ContentSourceSettingsTab v-else-if="props.tab === ContentSourceTab.Settings && canSet" :source="source" />
        <div v-else class="rounded-2xl border border-border bg-card p-2">
          <EmptyState :title="texts.page.settingsDenied" :description="texts.page.settingsDeniedDescription" />
        </div>
      </TabsGroupPanel>
    </LockedHeadLayout>
  </TabsGroup>
  <p v-else-if="overviewState === ReadState.Loading" class="text-sm text-muted-foreground" role="status">
    {{ texts.page.loading }}
  </p>
  <ReadFailure
    v-else-if="overviewState !== ReadState.Ready"
    :what="texts.read.source"
    :state="overviewState"
    :retry="session.refresh"
  />
  <div v-else-if="turnedOff" class="rounded-2xl border border-border bg-card p-2">
    <EmptyState :title="texts.page.turnedOff" :description="texts.page.turnedOffDescription">
      <template v-if="canOperate" #actions>
        <BackLink :to="{ kind: PlaceKind.Available }" :label="texts.page.available" />
      </template>
    </EmptyState>
  </div>
  <div v-else class="rounded-2xl border border-border bg-card p-2">
    <EmptyState :title="texts.page.notFound" :description="texts.page.notFoundDescription">
      <template #actions>
        <BackLink :to="{ kind: PlaceKind.Sources }" :label="texts.page.allSources" />
      </template>
    </EmptyState>
  </div>
</template>
