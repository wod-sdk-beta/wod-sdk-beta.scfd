<script setup lang="ts">
import { computed } from 'vue';
import { Card, StatCard, InertPill, InertPillVariant } from '@wod-sdk-beta/fe/presentation/display';
import { CoarseHitArea, Padding } from '@wod-sdk-beta/fe/foundation/styles';
import {
  type ContentSourceHealthModel,
  type ContentSourceOverviewModel,
  type RunModel,
  RunStatus,
  ContentSourceOverviewState,
  ContentSourceStatus,
  SubscriptionStatus,
} from '../../contracts';

import ConsoleLink from './ConsoleLink.vue';
import LastPostFollowUpCapturePill from './LastPostFollowUpCapturePill.vue';
import ReadFailure from './ReadFailure.vue';
import WorkerOffNotice from './WorkerOffNotice.vue';
import { isActiveRun, isFailedRun } from './ConsoleFormat';
import { combinedState, isReadKnown } from './ConsoleRead';

import { runCounts, RunTones } from './PipelineActivity';

import { useScfdConsole, type ConsolePlace } from './ScfdConsole';

import {
  contentSourceLastCollection,
  contentSourceRunState,
  contentSourceStateLabel,
} from './ContentSourcePresentation';

import { outcomeWords, plural, statusWords, whenOf } from './ContentSourceWords';
import { ReadState } from './ReadState';

import { PlaceKind } from './PlaceKind';

import { AttentionReasonKey } from './AttentionReasonKey';

/** The console's home: how the open workspace is doing -- collections, failures, attention and subscriptions. */
defineOptions({ name: 'HomePanel' });
const session = useScfdConsole();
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
const runsState = computed(() =>
  combinedState([pipelineState.value, ...pipelines.value.map((pipeline) => session.runStateOf(pipeline.id))]),
);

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
/** A latest run's line: its counts, or what holds a queued one. */
function foundWords(run: RunModel) {
  if (run.status !== RunStatus.Queued) return runCounts(run, true);
  const source = unavailableSourceOf(run);
  return source ? contentSourceStateLabel(source).toLowerCase() : 'waiting to start';
}
const failedRuns = computed(() => runs.value.filter(isFailedRun).length);
const attention = computed(() =>
  overviews.value.filter((source) => contentSourceRunState(source) === ContentSourceOverviewState.NeedsAttention),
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
  return [
    ...(sections || !selections ? [plural(sections, 'section')] : []),
    ...(selections ? [plural(selections, 'selection')] : []),
  ].join(' and ');
});
const latestRuns = computed(() => runs.value.slice(0, 6));

/** The line under a figure that cannot be shown yet. */
function pendingWords(state: ReadState) {
  return state === ReadState.Loading ? 'Loading…' : 'Could not load';
}

/** The pills that say why a source needs attention, beside its last collection. */
function reasonsOf(source: ContentSourceOverviewModel): AttentionReason[] {
  // An overview from a server that predates the health block carries none.
  const health: Partial<ContentSourceHealthModel> = source.health ?? {};
  const { pausedUntil, pauseReasonType: pauseReason, consecutiveFailures = 0 } = health;
  const reasons: AttentionReason[] = [];
  const unreadable =
    source.contentSourceStatus !== undefined &&
    source.contentSourceStatus !== ContentSourceStatus.Active &&
    source.contentSourceStatus !== ContentSourceStatus.Paused;
  if (unreadable)
    reasons.push({
      key: AttentionReasonKey.State,
      text: contentSourceStateLabel(source).toLowerCase(),
      tone: InertPillVariant.Danger,
    });
  if (pausedUntil && Date.parse(pausedUntil) > Date.now())
    reasons.push({
      key: AttentionReasonKey.Paused,
      text: ['reading paused', pauseReason && outcomeWords(pauseReason)].filter(Boolean).join(' · '),
      tone: InertPillVariant.Warning,
    });
  if (consecutiveFailures > 0)
    reasons.push({
      key: AttentionReasonKey.Failures,
      text: `${plural(consecutiveFailures, 'failure')} in a row`,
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
    <section aria-label="Health" class="grid grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-4">
      <StatCard
        label="Collections running"
        :value="isReadKnown(runsState) ? activeRuns : Unknown"
        :helper="isReadKnown(runsState) ? `Across ${plural(pipelines.length, 'section')}` : pendingWords(runsState)"
      />
      <StatCard
        label="Failed collections"
        :value="isReadKnown(runsState) ? failedRuns : Unknown"
        :helper="
          isReadKnown(runsState)
            ? 'Failed, interrupted or stopped early, recently; not page or item limits'
            : pendingWords(runsState)
        "
      />
      <StatCard
        label="Sources needing attention"
        :value="isReadKnown(overviewState) ? attention.length : Unknown"
        :helper="
          isReadKnown(overviewState)
            ? `${collected.length} of ${plural(overviews.length, 'source')} collected`
            : pendingWords(overviewState)
        "
      />
      <StatCard
        label="Active subscriptions"
        :value="isReadKnown(subscriptionState) ? activeSubscriptions.length : Unknown"
        v-bind="subscribersLink"
      >
        <template #helper>
          {{ isReadKnown(subscriptionState) ? `Following ${followedWords}` : pendingWords(subscriptionState) }}
          <!-- The Retry sits above the tile's link, which covers the whole card. -->
          <ReadFailure
            what="The subscriptions"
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
        <h2 class="mb-4 text-lg font-semibold">Latest collections</h2>
        <p v-if="runsState === ReadState.Loading" class="text-sm text-muted-foreground" role="status">
          Loading collections…
        </p>
        <template v-else>
          <ReadFailure
            :what="latestRuns.length ? 'Some sections’ collections' : 'The collections'"
            :state="runsState"
            :retry="session.refresh"
          />
          <ul v-if="latestRuns.length" class="divide-y divide-border" aria-label="Latest collections">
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
          <p v-else-if="isReadKnown(runsState)" class="text-sm text-muted-foreground">No collections yet.</p>
        </template>
      </Card>
      <Card :padding="Padding.Xl" class="self-start">
        <h2 class="mb-4 text-lg font-semibold">Needs attention</h2>
        <p v-if="overviewState === ReadState.Loading" class="text-sm text-muted-foreground" role="status">
          Loading sources…
        </p>
        <ReadFailure what="The sources" :state="overviewState" :retry="session.refresh" />
        <ul v-if="attention.length" class="divide-y divide-border" aria-label="Sources needing attention">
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
                v-bind="{ 'data-attention-reason': reason.key }"
              >
                {{ reason.text }}
              </InertPill>
            </div>
          </li>
        </ul>
        <p v-else-if="isReadKnown(overviewState)" class="text-sm text-muted-foreground">
          <template v-if="!overviews.length">Sources appear here once they are registered.</template>
          <template v-else>
            {{ unavailable.size ? 'Every available source is fine.' : 'Every source is fine.' }}
          </template>
        </p>
      </Card>
    </div>
  </div>
</template>
