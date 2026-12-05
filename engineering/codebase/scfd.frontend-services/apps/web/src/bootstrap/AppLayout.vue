<script lang="ts">
/** Who is signed in, as the account menu shows it. */
export interface ConsoleAccount {
  readonly name?: string;
  readonly description?: string;
  /** Ends the session; omitted, the menu has no sign-out row. */
  readonly onSignOut?: () => unknown;
  /** The sign-out row's label — `Disconnect` for an API key. */
  readonly signOutLabel?: string;
  readonly isBusy?: boolean;
}

/** The tabs of a source's page, as the trail names them. @internal */
const PostSourceTabLabels: Readonly<Record<string, string>> = {
  [RouteName.PostSourcePosts]: 'Posts',
  [RouteName.PostSourceProcessed]: 'Processed',
  [RouteName.PostSourcePipelines]: 'Pipelines',
  [RouteName.PostSourceRun]: 'Run audit',
  [RouteName.PostSourceRuns]: 'Runs',
  [RouteName.PostSourceSettings]: 'Settings',
};

/** What a pipeline's detail route adds to its crumb. @internal */
const PipelineDetailLabels: Readonly<Record<string, string>> = {
  [RouteName.PipelineRun]: 'Run audit',
  [RouteName.PipelineStageRun]: 'Run audit',
  [RouteName.PipelineLogs]: 'Logs',
  [RouteName.PipelineStageLogs]: 'Logs',
  [RouteName.PipelineDiscoveries]: 'Discoveries',
  [RouteName.PipelineStageDiscoveries]: 'Discoveries',
};

/** The routes that carry the Cards | Rows switch: Sources, Available and a source's Posts. @internal */
const ViewSwitchRoutes: readonly string[] = [RouteName.Sources, RouteName.Available, RouteName.PostSourcePosts];
</script>

<script setup lang="ts">
import { computed, useTemplateRef, watch } from 'vue';
import { RouterLink, useRoute, useRouter } from 'vue-router';
import { AppFrame } from '@wow-two-beta/fe/presentation/layout';
import { SectionHeadingSize } from '@wow-two-beta/fe/presentation/display';
import { RoutePageHeader } from '@wow-two-beta/fe/router';
import { WorkInitials, WorkLabels, publisherElementId, useScfdConsole } from '@wow-two-beta/fe-scfd/admin';
import type { PipelineStageKind } from '@wow-two-beta/fe-scfd/contracts';
import { RouteName } from '../application/navigation/RouteName';
import ConsoleNav from '../presentation/shell/ConsoleNav.vue';
import PhoneNav from '../presentation/shell/PhoneNav.vue';
import ConsoleTrail from '../presentation/shell/ConsoleTrail.vue';
import { publisherCrumbOf, postSourceCrumbOf, type TrailItem } from '../presentation/shell/ConsoleCrumbs';
import { phoneTrailOf } from '../presentation/shell/PhoneTitle';
import GalleryViewSwitch from '../presentation/shell/GalleryViewSwitch.vue';
import ScfdLogo from '../presentation/shell/ScfdLogo.vue';
import { destinationOf, isPipelineRoute, isPostSourceRoute } from '../presentation/shell/ConsoleDestinations';

/**
 * The console frame on the fe sdk `AppFrame`: the logo and version above the sidebar, the sidebar toggle, the trail to
 * the current page, the Cards | Rows switch on the galleries, the workspace switch and the account menu. The sidebar
 * lists SCFD's flow and collapses to an icon rail, remembered under `scfd.sidebar-collapsed`. On a phone the SDK frame
 * hides the top bar while the reader scrolls down and brings it back on the way up. A source's page locks its head
 * (`LockedHeadLayout`): from tablets up the page column below hands it main's height and its tab scrolls on its own.
 */
defineOptions({ name: 'AppLayout' });
const props = defineProps<{
  appVersion: string;
  /** The release the host serves now; the version badge offers a reload while the tab runs another. */
  runningVersion?: string | null;
  apiVersion?: string;
  account: ConsoleAccount;
}>();
defineSlots<{ default(): unknown; notice?(): unknown }>();
const route = useRoute();
const router = useRouter();
const session = useScfdConsole();
const frame = useTemplateRef<{ scrollToTop(): void }>('frame');

const routeName = computed(() => String(route.name ?? ''));
const isPostSource = computed(() => isPostSourceRoute(routeName.value));
const isPipeline = computed(() => isPipelineRoute(routeName.value));
/** The galleries carry the Cards | Rows switch: Sources, Available and a source's Posts. */
const hasViewSwitch = computed(() => ViewSwitchRoutes.includes(routeName.value));

/**
 * Page › publisher › source › tab › post, the last one the current page. The page is the first crumb on every page, never
 * its sidebar section. The publisher leads with its glyph and is left out for a source with no publisher or an unknown
 * one; the source leads with its type glyph and carries the type's label, or its name where `postSourceCrumbOf` says so
 * (the phone's short trail reuses these crumbs).
 */
const crumbs = computed<TrailItem[]>(() => {
  const place = destinationOf(routeName.value);
  if (!place) return [];
  const page = place.destination;
  const id = String(route.params['id'] ?? '');
  if (isPipeline.value) {
    const pipeline = session.pipelineOf(id);
    const label = pipeline ? session.pipelineLabel(pipeline) : 'Pipeline';
    const stage = typeof route.params['stage'] === 'string' ? route.params['stage'] : undefined;
    const detail = PipelineDetailLabels[routeName.value] ?? '';
    const stageLabel = stage ? WorkLabels[stage as PipelineStageKind] : '';
    // A stage's pipeline goes by its initials in the trail; the tooltip and screen readers keep the full words.
    const stageCrumb = stage
      ? { label: WorkInitials[stage as PipelineStageKind] ?? stageLabel, title: stageLabel }
      : { label: stageLabel };
    return [
      { label: page.label, href: router.resolve({ name: page.route }).href },
      stage || detail ? { label, href: router.resolve({ name: RouteName.Pipeline, params: { id } }).href } : { label },
      ...(stage
        ? [
            detail
              ? { ...stageCrumb, href: router.resolve({ name: RouteName.PipelineStage, params: { id, stage } }).href }
              : stageCrumb,
          ]
        : []),
      ...(detail ? [{ label: detail }] : []),
    ];
  }
  // The subject's own name once its page has read it (`pageTitle`); 'Subject' while it loads.
  if (routeName.value === RouteName.Subject)
    return [
      { label: page.label, href: router.resolve({ name: page.route }).href },
      { label: session.pageTitle.value ?? 'Subject' },
    ];
  if (!isPostSource.value) return [{ label: page.label }];
  const source = session.overviewOf(id);
  const publisher = source ? session.publisherOf(source.postPublisherId) : undefined;
  const isPost = routeName.value === RouteName.PostSourcePost;
  const isProcessedPost = routeName.value === RouteName.PostSourceProcessedPost;
  const tab = isPost ? 'Posts' : isProcessedPost ? 'Processed' : PostSourceTabLabels[routeName.value];
  const postSourceHref = router.resolve({ name: RouteName.Source, params: { id } }).href;
  const tabRoute = isProcessedPost ? RouteName.PostSourceProcessed : RouteName.PostSourcePosts;
  const tabHref = router.resolve({ name: tabRoute, params: { id } }).href;
  const publisherCrumbs = publisher
    ? [
        publisherCrumbOf(
          publisher,
          router.resolve({ name: RouteName.Sources, hash: `#${publisherElementId(publisher.id)}` }).href,
        ),
      ]
    : [];
  return [
    { label: page.label, href: router.resolve({ name: page.route }).href },
    ...publisherCrumbs,
    source
      ? postSourceCrumbOf(source, publisher, session.overviews.value, tab ? postSourceHref : undefined)
      : tab
        ? { label: 'Source', href: postSourceHref }
        : { label: 'Source' },
    ...(tab ? [isPost || isProcessedPost ? { label: tab, href: tabHref } : { label: tab }] : []),
    ...(isPost ? [{ label: 'Post' }] : []),
    ...(isProcessedPost ? [{ label: session.pageTitle.value ?? 'Post' }] : []),
  ];
});
/**
 * The phone bar's short trail, by `phoneTrailOf`. Its plain title is the page's title, so a plain crumb named by its
 * initials hands over its full words.
 */
const phoneCrumbs = computed(() =>
  phoneTrailOf({
    routeName: routeName.value,
    sourceName: session.overviewOf(String(route.params['id'] ?? ''))?.name,
    postTitle: session.pageTitle.value ?? undefined,
    crumbs: crumbs.value.map((item) => (!item.glyph && item.title ? { ...item, label: item.title } : item)),
  }),
);
const account = computed(() => {
  const [api, commit] = (props.apiVersion ?? '').split('+');
  return {
    ...props.account,
    showName: true,
    versions: [
      { label: 'Console', version: props.appVersion.split('+')[0] ?? props.appVersion },
      { label: 'API', version: api || '—', ...(commit ? { commit } : {}) },
    ],
  };
});

/** Opens a trail link through the router. @internal */
function navigate(href: string) {
  void router.push(href);
}

watch(
  () => route.path,
  () => {
    frame.value?.scrollToTop();
  },
);
</script>

<template>
  <AppFrame
    ref="frame"
    class="surface-ambient font-sans text-foreground"
    :version="props.appVersion"
    :running-version="props.runningVersion"
    :crumbs="crumbs"
    :account="account"
    collapse-storage-key="scfd.sidebar-collapsed"
    @navigate="navigate"
  >
    <!-- The frame keeps the 28px symbol (its default `--frame-brand-size`) at the rail-centred x in both states
         (shell.md § Bar). -->
    <template #brand="{ isRail }">
      <RouterLink :to="{ name: RouteName.Home }" class="flex shrink-0 items-center" aria-label="SCFD home">
        <ScfdLogo :compact="isRail" class="h-7" />
      </RouterLink>
    </template>
    <template #nav="{ isRail }"><ConsoleNav :collapsed="isRail" /></template>
    <template #phone-nav><PhoneNav /></template>
    <template #trail>
      <ConsoleTrail :crumbs="crumbs" :phone-crumbs="phoneCrumbs" @navigate="navigate" />
    </template>
    <template #bar-end>
      <div class="flex items-center gap-2 phone:hidden">
        <GalleryViewSwitch v-if="hasViewSwitch" />
      </div>
    </template>
    <template #notice>
      <div v-if="$slots.notice" class="mb-6"><slot name="notice"></slot></div>
    </template>
    <!-- A page on the SDK's LockedHeadLayout locks main (`data-page-locked`): this column then hands the page the height
         main leaves, and the page keeps the 40px end inside its own scroll region. -->
    <div
      class="space-y-6 pb-10 in-data-page-locked:flex in-data-page-locked:min-h-0 in-data-page-locked:flex-1 in-data-page-locked:flex-col in-data-page-locked:pb-0"
    >
      <div class="flex flex-wrap items-center justify-between gap-2 not-phone:hidden empty:hidden">
        <GalleryViewSwitch v-if="hasViewSwitch" />
      </div>
      <RoutePageHeader
        v-if="!isPostSource && !isPipeline && routeName !== RouteName.Subject"
        :size="SectionHeadingSize.Xl"
      />
      <slot></slot>
    </div>
  </AppFrame>
</template>
