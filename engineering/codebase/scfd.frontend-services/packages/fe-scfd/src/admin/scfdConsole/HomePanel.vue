<script setup lang="ts">
import { computed } from 'vue';
import { Card, StatCard, InertPill, InertPillVariant } from '@wod-sdk-beta/fe/presentation/display';
import { CoarseHitArea, Padding } from '@wod-sdk-beta/fe/foundation/styles';
import {
  type ContentSourceOverviewModel,
  type RunModel,
  RunStatus,
  ContentSourceCollectionStatus,
  ContentSourceStatus,
  SubscriptionStatus,
} from '../../contracts';

import ConsoleLink from './ConsoleLink.vue';
import LastPostFollowUpCapturePill from './LastPostFollowUpCapturePill.vue';
import ReadFailure from './ReadFailure.vue';
import WorkerOffNotice from './WorkerOffNotice.vue';
import { isActiveRun, isFailedRun } from './ConsoleFormat';
import { consoleNow } from './ConsoleClock';
import { combinedState, isReadKnown } from './ConsoleRead';

import { runCounts, RunTones } from './PipelineActivity';

import { useScfdConsole, type ConsolePlace } from './ScfdConsole';

import {
  contentSourceLastCollection,
  contentSourceRunState,
  contentSourceStateLabel,
} from './ContentSourcePresentation';

import { consoleLocale, consoleTexts } from './ConsoleLanguage';
import { outcomeWords, statusWords } from './RunWords';
import { whenOf } from './DateWords';
import { ReadState } from './ReadState';

import { PlaceKind } from './PlaceKind';

import { AttentionReasonKey } from './AttentionReasonKey';

/** The console's home: how the open workspace is doing -- collections, failures, attention and subscriptions. */
defineOptions({ name: 'HomePanel' });
const session = useScfdConsole();
const texts = computed(() => consoleTexts().schedules);
const { runs, overviews, overviewState, subscriptions, subscriptionState, pipelines, pipelineState, navigation } =
  session;

/** The figure a card shows until its read answers, or when it could not be read. @internal */
const Unknown = '—';

/** Why a source needs attention, beyond its last collection: one pill. @internal */
interface AttentionReason {
  readonly key: AttentionReasonKey;
  readonly text: string;
  readonly tone: InertPillVariant;
}

const SubscribersPlace: ConsolePlace = { kind: PlaceKind.Subscribers };

/** The runs of every section, which need the sections themselves first. */
const collectionsState = computed(() => combinedState([pipelineState.value, session.runsState.value]));

/** The sources this host cannot run, by id. */
const unavailable = computed(
  () =>
    new Map(overviews.value.filter((source) => !source.isAvailable).map((source) => [source.contentSourceId, source])),
);
/** A run's source, only when this host cannot run it. */
function unavailableSourceOf(run: RunModel) {
  return unavailable.value.get(session.pipelineOf(run.pipelineId)?.contentSourceId ?? '');
}
/** The runs that are waiting or working; an unavailable source's runs never move. */
const activeRuns = computed(() => runs.value.filter((run) => isActiveRun(run) && !unavailableSourceOf(run)).length);
/** A source's state in the middle of a line. */
function stateWords(source: ContentSourceOverviewModel) {
  return contentSourceStateLabel(source).toLocaleLowerCase(consoleLocale());
}
/** A latest run's line: its counts, or what holds a queued one. */
function foundWords(run: RunModel) {
  if (run.status !== RunStatus.Queued) return runCounts(run, true);
  const source = unavailableSourceOf(run);
  return source ? stateWords(source) : texts.value.home.waiting;
}
const failedRuns = computed(() => runs.value.filter(isFailedRun).length);
const attention = computed(() =>
  overviews.value.filter((source) => contentSourceRunState(source) === ContentSourceCollectionStatus.NeedsAttention),
);
const collected = computed(() =>
  overviews.value.filter((source) => source.isAvailable && source.sections.some((row) => row.isCollecting)),
);
const activeSubscriptions = computed(() =>
  subscriptions.value.filter((item) => item.status === SubscriptionStatus.Active),
);
/** What the active subscriptions follow: sections, and selections by tag, keyword or selector, which name none. */
const followedWords = computed(() => {
  const followed = activeSubscriptions.value.map((item) => item.pipelineId);
  const sections = new Set(followed.filter((id) => id)).size;
  const selections = followed.filter((id) => !id).length;
  const words = texts.value.home;
  if (!selections) return words.followingSections(sections);
  return sections ? words.followingBoth(sections, selections) : words.followingSelections(selections);
});
const latestRuns = computed(() => runs.value.slice(0, 6));

/** The line under a figure that cannot be shown yet. */
function pendingWords(state: ReadState) {
  return state === ReadState.Loading ? texts.value.home.loading : texts.value.home.notLoaded;
}

/** The pills that say why a source needs attention, beside its last collection. */
function reasonsOf(source: ContentSourceOverviewModel): AttentionReason[] {
  const { pausedUntil, pauseReasonType: pauseReason, consecutiveFailures = 0 } = source.health;
  const reasons: AttentionReason[] = [];
  if (source.contentSourceStatus !== ContentSourceStatus.Active)
    reasons.push({
      key: AttentionReasonKey.State,
      text: stateWords(source),
      tone: InertPillVariant.Danger,
    });
  if (pausedUntil && Date.parse(pausedUntil) > consoleNow().getTime())
    reasons.push({
      key: AttentionReasonKey.Paused,
      text: [texts.value.home.readingPaused, pauseReason && outcomeWords(pauseReason)].filter(Boolean).join(' · '),
      tone: InertPillVariant.Warning,
    });
  if (consecutiveFailures > 0)
    reasons.push({
      key: AttentionReasonKey.Failures,
      text: consoleTexts().sources.header.failuresInRow(consecutiveFailures),
      tone: InertPillVariant.Danger,
    });
  return reasons;
}

/** Opens Subscribers in the app; a modified click keeps the browser's own behaviour, such as a new tab. */
function openSubscribers(event: MouseEvent) {
  if (event.defaultPrevented || event.button !== 0 || event.metaKey || event.ctrlKey || event.shiftKey || event.altKey)
    return;
  event.preventDefault();
  navigation.value?.go(SubscribersPlace);
}

/** The active subscriptions card links to Subscribers when the app can navigate. */
const subscribersLink = computed(() => {
  const href = navigation.value?.href(SubscribersPlace);
  return href ? { href, onClick: openSubscribers } : {};
});
</script>

<template>
  <div class="space-y-6">
    <section :aria-label="texts.home.health" class="grid grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-4">
      <StatCard
        :label="texts.home.running"
        :value="isReadKnown(collectionsState) ? activeRuns : Unknown"
        :helper="isReadKnown(collectionsState) ? texts.home.across(pipelines.length) : pendingWords(collectionsState)"
      />
      <StatCard
        :label="texts.home.failed"
        :value="isReadKnown(collectionsState) ? failedRuns : Unknown"
        :helper="isReadKnown(collectionsState) ? texts.home.failedNote : pendingWords(collectionsState)"
      />
      <StatCard
        :label="texts.home.attentionSources"
        :value="isReadKnown(overviewState) ? attention.length : Unknown"
        :helper="
          isReadKnown(overviewState)
            ? texts.home.collected(collected.length, overviews.length)
            : pendingWords(overviewState)
        "
      />
      <StatCard
        :label="texts.home.subscriptions"
        :value="isReadKnown(subscriptionState) ? activeSubscriptions.length : Unknown"
        v-bind="subscribersLink"
      >
        <template #helper>
          {{ isReadKnown(subscriptionState) ? followedWords : pendingWords(subscriptionState) }}
          <!-- The Retry sits above the tile's link, which covers the whole card. -->
          <ReadFailure
            :what="texts.read.subscriptions"
            :state="subscriptionState"
            :retry="session.refresh"
            class="relative z-10 mt-1"
          />
        </template>
      </StatCard>
    </section>
    <WorkerOffNotice />
    <div class="grid grid-cols-[minmax(0,1fr)] gap-6 xl:grid-cols-[minmax(0,1fr)_22rem]">
      <Card :padding="Padding.Xl">
        <h2 class="mb-4 text-lg font-semibold">{{ texts.home.latest }}</h2>
        <p v-if="collectionsState === ReadState.Loading" class="text-sm text-muted-foreground" role="status">
          {{ texts.home.loadingCollections }}
        </p>
        <template v-else>
          <ReadFailure :what="texts.read.collections" :state="collectionsState" :retry="session.refresh" />
          <ul v-if="latestRuns.length" class="divide-y divide-border" :aria-label="texts.home.latest">
            <li
              v-for="run in latestRuns"
              :key="run.id"
              class="flex flex-wrap items-center gap-x-3 gap-y-1 py-3"
              v-bind="{ 'data-run': run.id }"
            >
              <InertPill :variant="RunTones[run.status]">{{ statusWords(run.status) }}</InertPill>
              <ConsoleLink
                v-if="session.pipelineOf(run.pipelineId)"
                :to="{ kind: PlaceKind.Source, id: session.pipelineOf(run.pipelineId)!.contentSourceId, run: run.id }"
                class="relative min-w-0 text-sm font-medium text-primary hover:underline"
                :class="CoarseHitArea.After"
              >
                <span class="block truncate">
                  {{ session.sourceName(session.pipelineOf(run.pipelineId)!.contentSourceId) }} ·
                  {{ session.sectionLabel(run.pipelineId) }}
                </span>
              </ConsoleLink>
              <span class="text-xs text-muted-foreground">{{ whenOf(run.finishedAtUtc ?? run.queuedAtUtc) }}</span>
              <span class="basis-full text-sm text-muted-foreground">
                {{ foundWords(run) }}
              </span>
            </li>
          </ul>
          <p v-else-if="isReadKnown(collectionsState)" class="text-sm text-muted-foreground">
            {{ texts.home.noCollections }}
          </p>
        </template>
      </Card>
      <Card :padding="Padding.Xl" class="self-start">
        <h2 class="mb-4 text-lg font-semibold">{{ texts.home.needsAttention }}</h2>
        <p v-if="overviewState === ReadState.Loading" class="text-sm text-muted-foreground" role="status">
          {{ texts.home.loadingSources }}
        </p>
        <ReadFailure :what="texts.read.sources" :state="overviewState" :retry="session.refresh" />
        <ul v-if="attention.length" class="divide-y divide-border" :aria-label="texts.home.attentionSources">
          <li
            v-for="source in attention"
            :key="source.contentSourceId"
            class="flex min-w-0 flex-col gap-1.5 py-3"
            v-bind="{ 'data-attention-source': source.contentSourceId }"
          >
            <ConsoleLink
              :to="{ kind: PlaceKind.Source, id: source.contentSourceId }"
              class="min-w-0 truncate text-sm font-medium hover:underline"
            >
              {{ source.name }}
            </ConsoleLink>
            <div class="flex flex-wrap items-center gap-1.5">
              <LastPostFollowUpCapturePill
                :collection="contentSourceLastCollection(source)"
                :content-source-id="source.contentSourceId"
              />
              <InertPill
                v-for="reason in reasonsOf(source)"
                :key="reason.key"
                :variant="reason.tone"
                is-wrapping
                v-bind="{ 'data-attention-reason': reason.key }"
              >
                {{ reason.text }}
              </InertPill>
            </div>
          </li>
        </ul>
        <p v-else-if="isReadKnown(overviewState)" class="text-sm text-muted-foreground">
          <template v-if="!overviews.length">{{ texts.home.noSources }}</template>
          <template v-else>
            {{ unavailable.size ? texts.home.availableFine : texts.home.allFine }}
          </template>
        </p>
      </Card>
    </div>
  </div>
</template>
