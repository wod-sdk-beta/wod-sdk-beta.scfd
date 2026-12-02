<script setup lang="ts">
import { computed, ref, shallowRef, useTemplateRef, watch } from 'vue';
import { useResizeObserver } from '@wow-two-beta/fe/foundation/observers';
import { Button, ButtonVariant } from '@wow-two-beta/fe/presentation/actions';
import {
  EmptyState,
  TabsGroup,
  TabsGroupList,
  TabsGroupPanel,
  TabsGroupTab,
} from '@wow-two-beta/fe/presentation/display';
import { LockedHeadLayout } from '@wow-two-beta/fe/presentation/layout';
import BackLink from './BackLink.vue';
import SourceRunsTab from './SourceRunsTab.vue';
import SourceHeader from './SourceHeader.vue';
import SourceOverviewTab from './SourceOverviewTab.vue';
import SourcePipelinesTab from './SourcePipelinesTab.vue';
import SourcePostsTab from './SourcePostsTab.vue';
import SourceProcessedTab from './SourceProcessedTab.vue';
import SourceSettingsTab from './SourceSettingsTab.vue';
import { useScfdConsole } from './ScfdConsole';
import {
  SourceFilterBarAttribute,
  SourceFilterHeightVar,
  SourceTabsHeightVar,
  sourceBodyClass,
  sourceHeadClass,
  sourceLayoutClass,
  sourcePageClass,
  sourceRegionClass,
  sourceTabsHeadClass,
} from './SourceHeadStyles';
import { scrollEdgeMask, useScrollEdges } from './UseScrollEdges';
import { GalleryView } from './SourceWords';
import { SourceFamily } from '../../contracts';
import { ReadState } from './ReadState';
import { SourceTab } from './SourceTab';
import { PlaceKind } from './PlaceKind';

/**
 * One source on its own page, as Wheelhouse opens a product: the header card over its tabs — Overview, Posts (what the
 * source gave), Processed (what the AI made of it, on a client that reads it), Runs and, for operators, Settings.
 * A tab's label carries no count: each tab counts in its own filter row, in its filter summary. Each tab is its own
 * place, `/sources/{id}/{tab}`, so a tab change goes through the host app's router. The strip scrolls sideways on a
 * narrow screen: it brings the open tab into view by moving its own scroll position, never the page's, and fades the
 * edge that has more tabs beyond it. On a phone its labels are one step smaller (`text-xs`), so more of the six show.
 *
 * From tablets up the head is locked by the fe sdk's `LockedHeadLayout`: the page fills the frame's main region, so main
 * never scrolls, and the open tab scrolls in the layout's body under the banner and the tabs, its filter bar stuck at
 * the top. The body is a scroll region while locked, so the router restores it per tab, and the tabs' loaders find it
 * as their scroller. On a phone the page scrolls in main: the banner scrolls away and the tabs and filters stick.
 */
defineOptions({ name: 'SourcePanel' });
const props = withDefaults(
  defineProps<{
    sourceId: string;
    tab?: SourceTab;
    view?: GalleryView;
    /** The UTC day, `YYYY-MM-DD`, the Runs tab narrows its runs to. */
    day?: string;
  }>(),
  { tab: SourceTab.Overview, view: GalleryView.Rows, day: undefined },
);
const session = useScfdConsole();
const { overviewState, navigation, canOperate, canWrite } = session;

const source = computed(() => session.overviewOf(props.sourceId));
/** A source its catalog entry turned off is registered but left out of the overview, so its page names that. */
const turnedOff = computed(() => {
  const registered = session.sourceOf(props.sourceId);
  return registered?.turnedOn === false ? registered : undefined;
});
const canSet = computed(() => canOperate.value && (canWrite('pipelines:manage') || canWrite('sources:manage')));
const tabs = computed(() => [
  { value: SourceTab.Overview, label: 'Overview' },
  { value: SourceTab.Posts, label: 'Posts' },
  ...(session.canReadProcessed.value ? [{ value: SourceTab.Processed, label: 'Processed' }] : []),
  ...(source.value?.family === SourceFamily.Instagram || session.client.value?.pipelineStages
    ? [{ value: SourceTab.Pipelines, label: 'Pipelines' }]
    : []),
  { value: SourceTab.Runs, label: 'Runs' },
  ...(canSet.value ? [{ value: SourceTab.Settings, label: 'Settings' }] : []),
]);

const list = ref<InstanceType<typeof TabsGroupList> | null>(null);
const listElement = computed(() => list.value?.el ?? null);
const edges = useScrollEdges(listElement);
const edgeFade = computed(() => scrollEdgeMask({ left: edges.left.value, right: edges.right.value }));
const tabKeys = computed(() => tabs.value.map((entry) => entry.value).join());

/**
 * Centers the open tab in the strip. It sets the strip's own `scrollLeft` from the tab's offset inside it (the strip is
 * the tab's offset parent), so the page never scrolls the way `scrollIntoView` would.
 */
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
// Centre it again when the strip changes width (a turned phone, a scrollbar coming or going): the offset set at mount
// was measured against the old width, and an end tab such as Runs was left up to that change off its place.
useResizeObserver(listElement, revealOpenTab);

/**
 * The drawn heights of the tab row, which a phone's filter bar sticks under, and of the open tab's filter bar, which
 * the `N new` pill sticks under. A part with no box measures 0 and sets no variable.
 */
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
  () => (filterBar.value = regionElement.value?.querySelector<HTMLElement>(`[${SourceFilterBarAttribute}]`) ?? null),
  { flush: 'post', immediate: true },
);
const headOffsets = computed(() => ({
  ...(tabRowHeight.value ? { [SourceTabsHeightVar]: `${tabRowHeight.value}px` } : {}),
  ...(filterHeight.value ? { [SourceFilterHeightVar]: `${filterHeight.value}px` } : {}),
}));

function choose(value: string) {
  if (value === props.tab) return;
  const tab = value as SourceTab;
  navigation.value?.go({ kind: PlaceKind.Source, id: props.sourceId, ...(tab === SourceTab.Overview ? {} : { tab }) });
}
</script>

<template>
  <TabsGroup
    v-if="source"
    :model-value="props.tab"
    activation-mode="manual"
    :class="sourcePageClass"
    :style="headOffsets"
    v-bind="{ 'data-source-page': '' }"
    @update:model-value="choose"
  >
    <LockedHeadLayout :class="sourceLayoutClass" :head-class="sourceHeadClass" :body-class="sourceBodyClass">
      <template #head>
        <div
          v-if="overviewState === ReadState.Stale"
          class="flex flex-wrap items-center gap-3 text-sm text-muted-foreground"
          role="status"
        >
          <p>Showing the last source details. The latest refresh failed.</p>
          <Button :variant="ButtonVariant.Outline" @click="session.refresh">Retry source</Button>
        </div>
        <SourceHeader :source="source" />
        <div ref="tab-row" class="min-w-0" :class="sourceTabsHeadClass" v-bind="{ 'data-source-tab-row': '' }">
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
      <TabsGroupPanel ref="region" :value="props.tab" :class="sourceRegionClass" v-bind="{ 'data-source-region': '' }">
        <SourceOverviewTab v-if="props.tab === SourceTab.Overview" :source="source" />
        <SourcePostsTab v-else-if="props.tab === SourceTab.Posts" :source="source" :view="props.view" />
        <SourceProcessedTab v-else-if="props.tab === SourceTab.Processed" :source="source" />
        <SourcePipelinesTab v-else-if="props.tab === SourceTab.Pipelines" :source="source" />
        <SourceRunsTab v-else-if="props.tab === SourceTab.Runs" :source="source" :day="props.day" />
        <SourceSettingsTab v-else-if="props.tab === SourceTab.Settings && canSet" :source="source" />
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
