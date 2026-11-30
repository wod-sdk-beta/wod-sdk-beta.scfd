<script setup lang="ts">
import { computed } from 'vue';
import { Button } from '@wow-two-beta/fe/presentation/actions';
import { Card, EmptyState, StatCard } from '@wow-two-beta/fe/presentation/display';
import { CoarseHitArea } from '@wow-two-beta/fe/foundation/styles';
import type { SourceHealthModel, SourceOverviewModel } from '../../contracts';
import ConsoleLink from './ConsoleLink.vue';
import CollectionPill from './CollectionPill.vue';
import LastPostFollowUpCapturePill from './LastPostFollowUpCapturePill.vue';
import WorkerOffNotice from './WorkerOffNotice.vue';
import { isActiveRun, isFailedRun } from './ConsoleFormat';
import { runCounts, RunTones } from './PipelineActivity';
import { useScfdConsole, type ConsolePlace } from './ScfdConsole';
import { sourceStateLabel } from './SourcePresentation';
import { outcomeWords, plural, statusWords, whenOf, type PillTone } from './SourceWords';

/**
 * The console's home: how the open workspace is doing — collections, failures, sources needing attention and the
 * subscriptions that follow its sections. A figure reads `—` until its read answers and when the read failed, so a
 * slow or failed read never shows as zero or as every source being fine; a failed source read says so above the
 * figures with a Retry, and a refresh that failed after an earlier one worked keeps the last figures and says they are
 * the last ones. Each source needing attention says why: its last collection, linked to the run when it stopped short,
 * then a reading pause, a state it cannot be read in, and its failures in a row. Each latest collection is toned by how
 * it ended and opens its run. The active subscriptions card opens Subscribers; a failed subscriptions read says so on
 * the card, with a Retry that reads only the subscriptions again.
 */
defineOptions({ name: 'HomePanel' });
const session = useScfdConsole();
const {
  containers,
  runs,
  overviews,
  overviewState,
  subscriptions,
  subscriptionState,
  pipelines,
  navigation,
  can,
  pending,
} = session;

/** How far a read has got, as the session reports its lists. @internal */
type ReadState = 'loading' | 'ready' | 'unavailable' | 'stale';

/** The figure a card shows until its read answers, or when it could not be read. @internal */
const Unknown = '—';

/** Why a source needs attention, beyond its last collection: one pill. @internal */
interface AttentionReason {
  readonly key: string;
  readonly text: string;
  readonly tone: PillTone;
}

const SubscribersPlace: ConsolePlace = { kind: 'subscribers' };

const sourcesKnown = computed(() => overviewState.value === 'ready' || overviewState.value === 'stale');
/**
 * The runs read, over every section: loading until each section's runs answered once, unavailable when one never
 * could be read; the whole refresh failing before the runs were read counts as unavailable too.
 */
const runsState = computed<ReadState>(() => {
  if (overviewState.value === 'loading') return 'loading';
  const states = pipelines.value.map((pipeline) => session.runStateOf(pipeline.id));
  if (states.includes('unavailable')) return 'unavailable';
  if (states.includes('loading')) return overviewState.value === 'unavailable' ? 'unavailable' : 'loading';
  return states.includes('stale') ? 'stale' : 'ready';
});
const runsKnown = computed(() => runsState.value === 'ready' || runsState.value === 'stale');
const subscriptionsKnown = computed(() => subscriptionState.value === 'ready' || subscriptionState.value === 'stale');

const activeRuns = computed(() => runs.value.filter(isActiveRun).length);
const failedRuns = computed(() => runs.value.filter(isFailedRun).length);
const attention = computed(() => overviews.value.filter((source) => source.state === 'needsAttention'));
const collected = computed(() => overviews.value.filter((source) => source.sections.some((row) => row.collecting)));
const activeSubscriptions = computed(() => subscriptions.value.filter((item) => item.state === 'active'));
/** The sections the active subscriptions follow. */
const followedSections = computed(() => new Set(activeSubscriptions.value.map((item) => item.pipelineId)).size);
const latestRuns = computed(() => runs.value.slice(0, 6));

/** The line under a figure that cannot be shown yet. */
function pendingWords(state: ReadState) {
  return state === 'loading' ? 'Loading…' : 'Could not load';
}

/** The pills that say why a source needs attention, beside its last collection. */
function reasonsOf(source: SourceOverviewModel): AttentionReason[] {
  // An overview from a server that predates the health block carries none.
  const health: Partial<SourceHealthModel> = source.health ?? {};
  const { pausedUntil, pauseReason, consecutiveFailures = 0 } = health;
  const reasons: AttentionReason[] = [];
  const unreadable =
    (source.sourceState !== undefined && source.sourceState !== 'active' && source.sourceState !== 'paused') ||
    source.permission === 'restricted' ||
    source.permission === 'denied';
  if (unreadable) reasons.push({ key: 'state', text: sourceStateLabel(source).toLowerCase(), tone: 'danger' });
  if (pausedUntil && Date.parse(pausedUntil) > Date.now())
    reasons.push({
      key: 'paused',
      text: ['reading paused', pauseReason && outcomeWords(pauseReason)].filter(Boolean).join(' · '),
      tone: 'warning',
    });
  if (consecutiveFailures > 0)
    reasons.push({ key: 'failures', text: `${plural(consecutiveFailures, 'failure')} in a row`, tone: 'danger' });
  return reasons;
}

/** Reads the workspace again: sources, sections, runs and subscriptions. */
function retry() {
  void session.refresh();
}

/** Reads the subscriptions again, alone. */
function retrySubscriptions() {
  void session.retrySubscriptions();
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
    <Card v-if="!containers.length" padding="sm">
      <EmptyState
        title="Start with the shared pool"
        description="The shared pool holds the sources and the posts your subscribers follow."
      >
        <template #actions>
          <Button
            v-if="can('tenants:manage') && can('containers:manage')"
            :is-loading="pending"
            @click="session.createPool"
          >
            Create shared pool
          </Button>
        </template>
      </EmptyState>
    </Card>
    <template v-else>
      <Card
        v-if="overviewState === 'unavailable'"
        padding="lg"
        class="flex flex-wrap items-center gap-3"
        v-bind="{ role: 'status', 'data-home-failed': '' }"
      >
        <p class="text-sm">Could not load the source list.</p>
        <Button variant="outline" size="sm" @click="retry">Retry</Button>
      </Card>
      <div
        v-else-if="overviewState === 'stale'"
        class="flex flex-wrap items-center gap-3 text-sm text-muted-foreground"
        role="status"
        v-bind="{ 'data-home-stale': '' }"
      >
        <p>Showing the last source list. The latest refresh failed.</p>
        <Button variant="outline" size="sm" @click="retry">Retry</Button>
      </div>
      <section aria-label="Health" class="grid grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <StatCard
          label="Collections running"
          :value="runsKnown ? activeRuns : Unknown"
          :helper="runsKnown ? `Across ${plural(pipelines.length, 'section')}` : pendingWords(runsState)"
        />
        <StatCard
          label="Failed collections"
          :value="runsKnown ? failedRuns : Unknown"
          :helper="
            runsKnown
              ? 'Failed, interrupted or stopped early, recently; not page or item limits'
              : pendingWords(runsState)
          "
        />
        <StatCard
          label="Sources needing attention"
          :value="sourcesKnown ? attention.length : Unknown"
          :helper="
            sourcesKnown
              ? `${collected.length} of ${plural(overviews.length, 'source')} collected`
              : pendingWords(overviewState)
          "
        />
        <StatCard
          label="Active subscriptions"
          :value="subscriptionsKnown ? activeSubscriptions.length : Unknown"
          v-bind="subscribersLink"
        >
          <template #helper>
            <template v-if="subscriptionState === 'loading'">{{ pendingWords(subscriptionState) }}</template>
            <template v-else-if="subscriptionState === 'ready'">
              Following {{ plural(followedSections, 'section') }}
            </template>
            <!-- The Retry sits above the tile's link, which covers the whole card. -->
            <span
              v-else
              class="inline-flex flex-wrap items-center gap-x-2 gap-y-1"
              v-bind="{ 'data-subscriptions-failed': subscriptionState }"
            >
              {{
                subscriptionState === 'stale'
                  ? `Following ${plural(followedSections, 'section')} · the latest read failed`
                  : pendingWords(subscriptionState)
              }}
              <Button variant="outline" size="sm" class="relative z-10" @click="retrySubscriptions">Retry</Button>
            </span>
          </template>
        </StatCard>
      </section>
      <WorkerOffNotice />
      <div class="grid grid-cols-[minmax(0,1fr)] gap-6 xl:grid-cols-[minmax(0,1fr)_22rem]">
        <Card padding="xl">
          <h2 class="mb-4 text-lg font-semibold">Latest collections</h2>
          <p v-if="runsState === 'loading'" class="text-sm text-muted-foreground" role="status">Loading collections…</p>
          <template v-else>
            <div
              v-if="runsState === 'unavailable'"
              class="flex flex-wrap items-center gap-3 text-sm"
              role="status"
              v-bind="{ 'data-runs-failed': '' }"
            >
              <p>
                {{
                  latestRuns.length ? 'Could not load every section’s collections.' : 'Could not load the collections.'
                }}
              </p>
              <Button v-if="overviewState !== 'unavailable'" variant="outline" size="sm" @click="retry">Retry</Button>
            </div>
            <ul v-if="latestRuns.length" class="divide-y divide-border" aria-label="Latest collections">
              <li
                v-for="run in latestRuns"
                :key="run.id"
                class="flex flex-wrap items-center gap-x-3 gap-y-1 py-3"
                v-bind="{ 'data-run': run.id }"
              >
                <CollectionPill :tone="RunTones[run.status]">{{ statusWords(run.status) }}</CollectionPill>
                <ConsoleLink
                  v-if="session.pipelineOf(run.pipelineId)"
                  :to="{ kind: 'source', id: session.pipelineOf(run.pipelineId)!.sourceId, run: run.id }"
                  class="relative min-w-0 text-sm font-medium text-primary hover:underline"
                  :class="CoarseHitArea.After"
                >
                  <span class="block truncate">
                    {{ session.sourceName(session.pipelineOf(run.pipelineId)!.sourceId) }} ·
                    {{ session.sectionLabel(run.pipelineId) }}
                  </span>
                </ConsoleLink>
                <span class="text-xs text-muted-foreground">{{ whenOf(run.finishedAtUtc ?? run.queuedAtUtc) }}</span>
                <span class="basis-full text-sm text-muted-foreground">
                  {{ run.status === 'queued' ? 'waiting to start' : runCounts(run, true) }}
                </span>
              </li>
            </ul>
            <p v-else-if="runsState !== 'unavailable'" class="text-sm text-muted-foreground">No collections yet.</p>
          </template>
        </Card>
        <Card padding="xl" class="self-start">
          <h2 class="mb-4 text-lg font-semibold">Needs attention</h2>
          <p v-if="overviewState === 'loading'" class="text-sm text-muted-foreground" role="status">Loading sources…</p>
          <p v-else-if="overviewState === 'unavailable'" class="text-sm text-muted-foreground" role="status">
            Could not load the sources.
          </p>
          <ul v-else-if="attention.length" class="divide-y divide-border" aria-label="Sources needing attention">
            <li
              v-for="source in attention"
              :key="source.sourceId"
              class="flex min-w-0 flex-col gap-1.5 py-3"
              v-bind="{ 'data-attention-source': source.sourceId }"
            >
              <ConsoleLink
                :to="{ kind: 'source', id: source.sourceId }"
                class="min-w-0 truncate text-sm font-medium hover:underline"
              >
                {{ source.name }}
              </ConsoleLink>
              <div class="flex flex-wrap items-center gap-1.5">
                <LastPostFollowUpCapturePill
                  :collection="source.lastPostFollowUpCapture"
                  :source-id="source.sourceId"
                />
                <CollectionPill
                  v-for="reason in reasonsOf(source)"
                  :key="reason.key"
                  :tone="reason.tone"
                  v-bind="{ 'data-attention-reason': reason.key }"
                >
                  {{ reason.text }}
                </CollectionPill>
              </div>
            </li>
          </ul>
          <p v-else class="text-sm text-muted-foreground">
            {{ overviews.length ? 'Every source is fine.' : 'Sources appear here once they are registered.' }}
          </p>
        </Card>
      </div>
    </template>
  </div>
</template>
