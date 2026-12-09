<script setup lang="ts">
import { computed, shallowRef, watchEffect } from 'vue';
import { RouterLink, useRoute } from 'vue-router';
import { SidebarMenu, SidebarMenuItem, SidebarMenuSection } from '@wow-two-beta/fe/presentation/nav';
import { Tooltip, Placement } from '@wow-two-beta/fe/presentation/overlays';
import {
  OtherPublisherKey,
  PostSourceIcon,
  WorkInitials,
  WorkLabels,
  publisherElementId,
  useScfdConsole,
} from '@wow-two-beta/fe-scfd/admin';
import { type PipelineStageKind, WorkType } from '@wow-two-beta/fe-scfd/contracts';
import { RouteName } from '../../application/navigation/RouteName';
import ConsoleIcon from './ConsoleIcon.vue';
import { ConsoleSections, destinationOf, isPipelineRoute, isPostSourceRoute } from './ConsoleDestinations';
import { Size } from '@wow-two-beta/fe/foundation/styles';

/**
 * The sidebar: SCFD's flow from source to subscriber — Home, Collect, Deliver, System — full or as an icon rail,
 * where labels stay for assistive technology and as tooltips. Keeps links to the last source and pipeline in the workspace.
 */
defineOptions({ name: 'ConsoleNav' });
const props = withDefaults(defineProps<{ collapsed?: boolean }>(), { collapsed: false });
const route = useRoute();
const session = useScfdConsole();
const routeName = computed(() => String(route.name ?? ''));
const inPostSource = computed(() => isPostSourceRoute(routeName.value));
const inPipeline = computed(() => isPipelineRoute(routeName.value));
const labelClass = computed(() => (props.collapsed ? 'sr-only' : 'min-w-0 flex-1 truncate text-start'));

const focusedPostSource = shallowRef<{ client: object | null; id: string }>();
const focusedStage = shallowRef<{ pipelineId: string; kind: PipelineStageKind }>();
watchEffect(() => {
  const client = session.client.value;
  const id = String(route.params['id'] ?? '');
  if (inPipeline.value) {
    const pipeline = session.pipelineOf(id);
    if (pipeline) {
      focusedPostSource.value = { client, id: pipeline.postSourceId };
      session.focusedPipelineId.value = id;
      const stage = route.params['stage'];
      focusedStage.value =
        stage === WorkType.PostPreviewCapture ||
        stage === WorkType.PostFollowUpCapture ||
        stage === WorkType.PostContentProcessing
          ? { pipelineId: id, kind: stage }
          : undefined;
    }
  } else if (inPostSource.value && session.overviewOf(id)) {
    focusedPostSource.value = { client, id };
  }
});

const trail = computed(() => {
  if (focusedPostSource.value?.client !== session.client.value) return undefined;
  const id = focusedPostSource.value.id;
  const source = session.overviewOf(id);
  if (!source) return undefined;
  const publisher = session.publisherOf(source.postPublisherId);
  const focused = session.pipelineOf(session.focusedPipelineId.value);
  const pipelineId = focused?.postSourceId === id ? focused.id : source.sections[0]?.pipelineId;
  const stage = focusedStage.value?.pipelineId === pipelineId ? focusedStage.value?.kind : undefined;
  const section = pipelineId ? session.sectionLabel(pipelineId) : '';
  const stageLabel = stage ? WorkLabels[stage] : undefined;
  return {
    id,
    source,
    publisher: { key: publisher?.id ?? OtherPublisherKey, name: publisher?.name ?? 'Other' },
    pipeline:
      pipelineId && session.can('pipelines:read')
        ? {
            id: pipelineId,
            // A stage's pipeline goes by its initials here; the tooltip and the link's name keep the full words.
            label: stage ? (WorkInitials[stage] ?? `${stageLabel} pipeline`) : section,
            action: stageLabel ? `Open ${stageLabel} pipeline for ${section}` : `Open ${section} pipelines`,
            to: stage
              ? { name: RouteName.PipelineStage, params: { id: pipelineId, stage } }
              : { name: RouteName.Pipeline, params: { id: pipelineId } },
          }
        : undefined,
  };
});
const activeDestination = computed(() => {
  const current = destinationOf(routeName.value)?.destination.route;
  if (current === RouteName.Sources && trail.value && inPostSource.value) return undefined;
  if (current === RouteName.Pipelines && trail.value?.pipeline && inPipeline.value) return undefined;
  return current;
});
/** Each destination's count beside its label: sources, the sources still to turn on, subscribers. */
const counts = computed<Record<string, number | undefined>>(() => ({
  sources: session.overviews.value.length || undefined,
  available: session.availableCount.value || undefined,
  subscribers: session.tenants.value.length || undefined,
}));
/** The destinations this session sees: Available is the operator's. */
const sections = computed(() =>
  ConsoleSections.map((section) => ({
    ...section,
    destinations: section.destinations.filter((destination) => !destination.operatorOnly || session.canOperate.value),
  })),
);
</script>

<template>
  <SidebarMenu
    v-bind="{ 'aria-label': 'Console' }"
    :is-collapsed="props.collapsed"
    class="min-h-0 flex-1 overflow-y-auto overflow-x-hidden [scrollbar-width:thin]"
  >
    <!-- Home's section has no label, so no heading row in either state: its icons and the ones below hold their place
         when the sidebar collapses. -->
    <SidebarMenuSection v-for="section in sections" :key="section.label ?? ''" :label="section.label">
      <template v-for="destination in section.destinations" :key="destination.route">
        <Tooltip
          :content="destination.label"
          :is-disabled="!props.collapsed"
          :open-delay="150"
          :placement="Placement.Right"
        >
          <SidebarMenuItem as-child :is-active="activeDestination === destination.route">
            <template #icon><ConsoleIcon :name="destination.icon" /></template>
            <template v-if="counts[destination.route]" #trailing>
              <span class="text-xs tabular-nums text-muted-foreground">{{ counts[destination.route] }}</span>
            </template>
            <RouterLink :to="{ name: destination.route }">
              <span :class="labelClass">{{ destination.label }}</span>
            </RouterLink>
          </SidebarMenuItem>
        </Tooltip>
        <li v-if="destination.route === RouteName.Sources && trail" class="flex flex-col">
          <ul
            aria-label="Open source"
            class="flex flex-col gap-0.5"
            :class="props.collapsed ? 'rounded-lg bg-muted/70 py-0.5' : 'ms-4 border-s border-border ps-2 pt-0.5'"
          >
            <Tooltip
              :content="`${trail.publisher.name}: all its sources`"
              :open-delay="150"
              :placement="Placement.Right"
            >
              <SidebarMenuItem as-child>
                <template #icon><ConsoleIcon name="publisher" :size="15" /></template>
                <RouterLink
                  :to="{ name: RouteName.Sources, hash: `#${publisherElementId(trail.publisher.key)}` }"
                  class="h-8 text-sm"
                >
                  <span :class="labelClass">{{ trail.publisher.name }}</span>
                </RouterLink>
              </SidebarMenuItem>
            </Tooltip>
            <li class="flex flex-col">
              <ul :class="props.collapsed ? '' : 'ms-3 border-s border-border ps-2'">
                <Tooltip
                  :content="trail.source.name"
                  :is-disabled="!props.collapsed"
                  :open-delay="150"
                  :placement="Placement.Right"
                >
                  <SidebarMenuItem as-child :is-active="inPostSource && route.params['id'] === trail.id">
                    <template #icon>
                      <PostSourceIcon
                        :type="trail.source.type"
                        :read-method="trail.source.readMethod"
                        :favicon-url="trail.source.faviconUrl"
                        :size="Size.Xs"
                        bare
                      />
                    </template>
                    <RouterLink :to="{ name: RouteName.Source, params: { id: trail.id } }">
                      <span :class="labelClass">{{ trail.source.name }}</span>
                    </RouterLink>
                  </SidebarMenuItem>
                </Tooltip>
                <Tooltip
                  v-if="trail.pipeline"
                  :content="trail.pipeline.action"
                  :open-delay="150"
                  :placement="Placement.Right"
                >
                  <SidebarMenuItem as-child :is-active="inPipeline && route.params['id'] === trail.pipeline.id">
                    <template #icon><ConsoleIcon name="pipelines" :size="15" /></template>
                    <RouterLink
                      :to="trail.pipeline.to"
                      :aria-label="trail.pipeline.action"
                      class="mt-1 h-8 border border-border text-xs"
                    >
                      <span :class="labelClass">{{ trail.pipeline.label }}</span>
                    </RouterLink>
                  </SidebarMenuItem>
                </Tooltip>
              </ul>
            </li>
          </ul>
        </li>
      </template>
    </SidebarMenuSection>
  </SidebarMenu>
</template>
