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
const ContentSourceTabTitles: Readonly<Partial<Record<string, ShellTitle>>> = {
  [RouteName.ContentSourcePosts]: 'posts',
  [RouteName.ContentSourceProcessed]: 'processed',
  [RouteName.ContentSourcePipelines]: 'pipelines',
  [RouteName.ContentSourceRun]: 'runAudit',
  [RouteName.ContentSourceRuns]: 'runs',
  [RouteName.ContentSourceSettings]: 'settings',
};

/** What a pipeline's detail route adds to its crumb. @internal */
const PipelineDetailTitles: Readonly<Partial<Record<string, ShellTitle>>> = {
  [RouteName.PipelineRun]: 'runAudit',
  [RouteName.PipelineStageRun]: 'runAudit',
  [RouteName.PipelineOverview]: 'overview',
  [RouteName.PipelineStageOverview]: 'overview',
  [RouteName.PipelineLogs]: 'logs',
  [RouteName.PipelineStageLogs]: 'logs',
  [RouteName.PipelineDiscoveries]: 'discoveries',
  [RouteName.PipelineStageDiscoveries]: 'discoveries',
};

/** The shell's text a route's title names; nothing for a route without one. @internal */
const titleOf = (title: ShellTitle | undefined) => title && shellTexts()[title];

/** The routes that carry the Cards | Rows switch: Sources, Available and a source's Posts. @internal */
const ViewSwitchRoutes: readonly string[] = [RouteName.Sources, RouteName.Available, RouteName.ContentSourcePosts];

/** The routes outside a source and a pipeline whose panel draws the page's heading, under its back link. @internal */
const OwnHeadingRoutes: readonly string[] = [RouteName.Subject, RouteName.Run];
</script>

<script setup lang="ts">
import { computed, useTemplateRef, watch } from 'vue';
import { RouterLink, useRoute, useRouter } from 'vue-router';
import { AppFrame } from '@wod-sdk-beta/fe/presentation/layout';
import { SectionHeadingSize } from '@wod-sdk-beta/fe/presentation/display';
import { RoutePageHeader } from '@wod-sdk-beta/fe/router';
import {
  ConsoleLocales,
  consoleLanguage,
  WorkInitials,
  WorkLabels,
  publisherElementId,
  useScfdConsole,
  type ConsoleLanguage,
} from '@wod-sdk-beta/fe-scfd/admin';
import type { PipelineStageKind } from '@wod-sdk-beta/fe-scfd/contracts';
import { shellLanguage, shellTexts } from '../application/language/ShellLanguage';
import type { ShellTitle } from '../application/language/texts/EnglishShell';
import { RouteName } from '../application/navigation/RouteName';
import ConsoleNav from '../presentation/shell/ConsoleNav.vue';
import PhoneNav from '../presentation/shell/PhoneNav.vue';
import ConsoleTrail from '../presentation/shell/ConsoleTrail.vue';
import { publisherCrumbOf, contentSourceCrumbOf, type TrailItem } from '../presentation/shell/ConsoleCrumbs';
import { phoneTrailOf } from '../presentation/shell/PhoneTitle';
import GalleryViewSwitch from '../presentation/shell/GalleryViewSwitch.vue';
import ScfdLogo from '../presentation/shell/ScfdLogo.vue';
import { destinationOf, isPipelineRoute, isContentSourceRoute } from '../presentation/shell/ConsoleDestinations';

/** The console frame on the fe sdk `AppFrame`: sidebar, trail, gallery switch, workspace switch and account menu. */
defineOptions({ name: 'AppLayout' });
const props = defineProps<{
  appVersion: string;
  /** The release the host serves now; the version badge offers a reload while the tab runs another. */
  runningVersion?: string | null;
  apiVersion?: string;
  account: ConsoleAccount;
}>();
const emit = defineEmits<{ chooseLanguage: [language: ConsoleLanguage] }>();
defineSlots<{ default(): unknown; notice?(): unknown }>();
const route = useRoute();
const router = useRouter();
const session = useScfdConsole();
const frame = useTemplateRef<{ scrollToTop(): void }>('frame');

const routeName = computed(() => String(route.name ?? ''));
const isContentSource = computed(() => isContentSourceRoute(routeName.value));
const isPipeline = computed(() => isPipelineRoute(routeName.value));
/** The galleries carry the Cards | Rows switch: Sources, Available and a source's Posts. */
const hasViewSwitch = computed(() => ViewSwitchRoutes.includes(routeName.value));

/** Page › publisher › source › tab › post, the last one the current page; the phone trail reuses these crumbs. */
const crumbs = computed<TrailItem[]>(() => {
  const place = destinationOf(routeName.value);
  if (!place) return [];
  const page = place.destination;
  const id = String(route.params['id'] ?? '');
  if (isPipeline.value) {
    const pipeline = session.pipelineOf(id);
    const label = pipeline ? session.pipelineLabel(pipeline) : shellTexts().pipeline;
    const stage = typeof route.params['stage'] === 'string' ? route.params['stage'] : undefined;
    const detail = titleOf(PipelineDetailTitles[routeName.value]);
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
      { label: session.pageTitle.value ?? shellTexts().subject },
    ];
  if (routeName.value === RouteName.Run)
    return [{ label: page.label, href: router.resolve({ name: page.route }).href }, { label: shellTexts().runAudit }];
  if (!isContentSource.value) return [{ label: page.label }];
  const source = session.overviewOf(id);
  const publisher = source ? session.publisherOf(source.contentPublisherId) : undefined;
  const isPost = routeName.value === RouteName.ContentSourcePost;
  const isProcessedPost = routeName.value === RouteName.ContentSourceProcessedPost;
  const tab = isPost
    ? shellTexts().posts
    : isProcessedPost
      ? shellTexts().processed
      : titleOf(ContentSourceTabTitles[routeName.value]);
  const contentSourceHref = router.resolve({ name: RouteName.Source, params: { id } }).href;
  const tabRoute = isProcessedPost ? RouteName.ContentSourceProcessed : RouteName.ContentSourcePosts;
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
      ? contentSourceCrumbOf(source, publisher, session.overviews.value, tab ? contentSourceHref : undefined)
      : tab
        ? { label: shellTexts().source, href: contentSourceHref }
        : { label: shellTexts().source },
    ...(tab ? [isPost || isProcessedPost ? { label: tab, href: tabHref } : { label: tab }] : []),
    // The post's own title once its page has read it (`pageTitle`); 'Post' while it loads.
    ...(isPost || isProcessedPost ? [{ label: session.pageTitle.value ?? shellTexts().post }] : []),
  ];
});
/** The phone bar's short trail, by `phoneTrailOf`. */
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
    locales: ConsoleLocales,
    versions: [
      { label: shellTexts().versions.console, version: props.appVersion.split('+')[0] ?? props.appVersion },
      { label: shellTexts().versions.api, version: api || '—', ...(commit ? { commit } : {}) },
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
    :locale="consoleLanguage()"
    collapse-storage-key="scfd.sidebar-collapsed"
    @update:locale="emit('chooseLanguage', $event as ConsoleLanguage)"
    @update:account-open="$event && shellLanguage.preload()"
    @navigate="navigate"
  >
    <!-- The frame keeps the 28px symbol at the rail-centred x in both states (shell.md § Bar). -->
    <template #brand="{ isRail }">
      <RouterLink :to="{ name: RouteName.Home }" class="flex shrink-0 items-center" :aria-label="shellTexts().nav.home">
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
    <!-- A LockedHeadLayout page locks main (`data-page-locked`): this column hands the page the height main leaves. -->
    <div
      class="space-y-6 pb-10 in-data-page-locked:flex in-data-page-locked:min-h-0 in-data-page-locked:flex-1 in-data-page-locked:flex-col in-data-page-locked:pb-0"
    >
      <div class="flex flex-wrap items-center justify-between gap-2 not-phone:hidden empty:hidden">
        <GalleryViewSwitch v-if="hasViewSwitch" />
      </div>
      <RoutePageHeader
        v-if="!isContentSource && !isPipeline && !OwnHeadingRoutes.includes(routeName)"
        :size="SectionHeadingSize.Xl"
      />
      <slot></slot>
    </div>
  </AppFrame>
</template>
