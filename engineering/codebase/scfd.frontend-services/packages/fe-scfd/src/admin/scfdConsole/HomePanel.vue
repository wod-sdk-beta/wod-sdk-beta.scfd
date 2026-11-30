<script setup lang="ts">
import { computed } from 'vue';
import { Button } from '@wow-two-beta/fe/presentation/actions';
import { Card, EmptyState, StatCard } from '@wow-two-beta/fe/presentation/display';
import ConsoleLink from './ConsoleLink.vue';
import CollectionPill from './CollectionPill.vue';
import WorkerOffNotice from './WorkerOffNotice.vue';
import { isActiveRun, isFailedRun } from './ConsoleFormat';
import { useScfdConsole } from './ScfdConsole';
import { plural, runFoundWords, StateWords, statusWords, whenOf } from './SourceWords';
import { CoarseHitArea } from '@wow-two-beta/fe/foundation/styles';

/** The console's home: how the open workspace is doing — collections, failures, sources needing attention, delivery. */
defineOptions({ name: 'HomePanel' });
const session = useScfdConsole();
const { containers, runs, overviews, subscriptions, pipelines, can, pending, createPool } = session;

const activeRuns = computed(() => runs.value.filter(isActiveRun).length);
const failedRuns = computed(() => runs.value.filter(isFailedRun).length);
const attention = computed(() => overviews.value.filter((source) => source.state === 'needsAttention'));
const collected = computed(() => overviews.value.filter((source) => source.sections.some((row) => row.collecting)));
const activeSubscriptions = computed(() => subscriptions.value.filter((item) => item.state === 'active').length);
const latestRuns = computed(() => runs.value.slice(0, 6));
</script>

<template>
  <div class="space-y-6">
    <Card v-if="!containers.length" class="p-2">
      <EmptyState
        title="Start with the shared pool"
        description="The shared pool holds the sources and the posts your subscribers follow."
      >
        <template #actions>
          <Button v-if="can('tenants:manage') && can('containers:manage')" :is-loading="pending" @click="createPool">
            Create shared pool
          </Button>
        </template>
      </EmptyState>
    </Card>
    <template v-else>
      <section aria-label="Health" class="grid grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <StatCard
          label="Collections running"
          :value="activeRuns"
          :helper="`Across ${plural(pipelines.length, 'section')}`"
        />
        <StatCard
          label="Failed collections"
          :value="failedRuns"
          helper="Failed, interrupted or stopped early, recently; not page or item limits"
        />
        <StatCard
          label="Sources needing attention"
          :value="attention.length"
          :helper="`${collected.length} of ${plural(overviews.length, 'source')} collected`"
        />
        <StatCard
          label="Delivery lag"
          value="—"
          :helper="`Not reported yet · ${plural(activeSubscriptions, 'active subscription')}`"
        />
      </section>
      <WorkerOffNotice />
      <div class="grid grid-cols-[minmax(0,1fr)] gap-6 xl:grid-cols-[minmax(0,1fr)_22rem]">
        <Card class="p-6">
          <h2 class="mb-4 text-lg font-semibold">Latest collections</h2>
          <ul v-if="latestRuns.length" class="divide-y divide-border" aria-label="Latest collections">
            <li v-for="run in latestRuns" :key="run.id" class="flex flex-wrap items-center gap-x-3 gap-y-1 py-3">
              <CollectionPill>{{ statusWords(run.status) }}</CollectionPill>
              <ConsoleLink
                v-if="session.pipelineOf(run.pipelineId)"
                :to="{ kind: 'source', id: session.pipelineOf(run.pipelineId)!.sourceId, tab: 'activity' }"
                class="relative min-w-0 text-sm font-medium text-primary hover:underline"
                :class="CoarseHitArea.After"
              >
                <span class="block truncate">
                  {{ session.sourceName(session.pipelineOf(run.pipelineId)!.sourceId) }} ·
                  {{ session.sectionLabel(run.pipelineId) }}
                </span>
              </ConsoleLink>
              <span class="text-xs text-muted-foreground">{{ whenOf(run.finishedAtUtc ?? run.queuedAtUtc) }}</span>
              <span class="basis-full text-sm text-muted-foreground">{{ runFoundWords(run) }}</span>
            </li>
          </ul>
          <p v-else class="text-sm text-muted-foreground">No collections yet.</p>
        </Card>
        <Card class="self-start p-6">
          <h2 class="mb-4 text-lg font-semibold">Needs attention</h2>
          <ul v-if="attention.length" class="divide-y divide-border" aria-label="Sources needing attention">
            <li v-for="source in attention" :key="source.sourceId" class="flex items-center justify-between gap-3 py-3">
              <ConsoleLink
                :to="{ kind: 'source', id: source.sourceId }"
                class="truncate text-sm font-medium hover:underline"
              >
                {{ source.name }}
              </ConsoleLink>
              <CollectionPill>{{ StateWords[source.state] }}</CollectionPill>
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
