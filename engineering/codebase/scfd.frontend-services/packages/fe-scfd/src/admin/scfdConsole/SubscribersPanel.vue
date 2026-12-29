<script setup lang="ts">
import { computed, ref, watch } from 'vue';
import { usePolling } from '@wod-sdk-beta/fe/foundation/net';
import { Button, ButtonVariant } from '@wod-sdk-beta/fe/presentation/actions';
import { InertPill, Card } from '@wod-sdk-beta/fe/presentation/display';
import { TextInput } from '@wod-sdk-beta/fe/presentation/forms';
import { type SubscriptionModel, SubscriptionStatus, SubscriptionType, ScfdScopeConstants } from '../../contracts';
import { ChoicePicker } from '../../to-extract/presentation/forms/choicePicker';
import ConsoleLink from './ConsoleLink.vue';
import { combinedState, isReadKnown } from './ConsoleRead';
import ReadFailure from './ReadFailure.vue';
import { consoleTexts } from './ConsoleLanguage';
import { useScfdConsole } from './ScfdConsole';
import { agoOf, dateOf, dateTimeOf } from './DateWords';
import { CoarseHitArea, Padding } from '@wod-sdk-beta/fe/foundation/styles';
import { ButtonType } from '@wod-sdk-beta/fe/foundation/dom';
import { ReadState } from './ReadState';
import { PlaceKind } from './PlaceKind';

/** How often the subscriptions are read while the panel is open; the server notes a pull to the minute (ms). @internal */
const LagPollMs = 60_000;

/** What a filter key of one tag starts with. @internal */
const TagFilterPrefix = 'tag:';

/** Who receives posts: the subscribers and their subscriptions, each naming the source and section, tag or keyword. */
defineOptions({ name: 'SubscribersPanel' });
const session = useScfdConsole();
const texts = computed(() => consoleTexts().subscribers);
const { tenants, tenantState, subscriptions, subscriptionState, pipelines, pipelineState } = session;
const { pending, can, arePermissionsKnown, registerTenant, subscribe } = session;
const props = defineProps<{ section?: string }>();
// A tab seen again reads every list by itself.
usePolling(session.readSubscriptions, { intervalMs: LagPollMs, refreshOnResume: false });
const name = ref('');
const tenantId = ref('');
const contentSourceId = ref('');
const pipelineId = ref('');
const selectedSection = computed(() =>
  props.section ? pipelines.value.find((pipeline) => pipeline.id === props.section) : undefined,
);
const visibleSubscriptions = computed(() =>
  props.section
    ? subscriptions.value.filter((row) => row.pipelineId === props.section && row.status === SubscriptionStatus.Active)
    : subscriptions.value,
);
/** A section's subscribers are found through its subscriptions, so they need both reads. */
const visibleTenantState = computed(() =>
  props.section ? combinedState([tenantState.value, subscriptionState.value]) : tenantState.value,
);
const visibleTenants = computed(() => {
  if (!props.section) return tenants.value;
  const ids = new Set(visibleSubscriptions.value.map((row) => row.tenantId));
  return tenants.value.filter((tenant) => ids.has(tenant.id));
});

const subscriberChoices = computed(() => tenants.value.map((item) => ({ value: item.id, label: item.name })));
const contentSourceChoices = computed(() =>
  [...new Set(pipelines.value.map((item) => item.contentSourceId))].map((id) => ({
    value: id,
    label: session.sourceName(id),
  })),
);
const sectionChoices = computed(() =>
  pipelines.value
    .filter((item) => item.contentSourceId === contentSourceId.value)
    .map((item) => ({ value: item.id, label: session.sectionLabel(item.id) })),
);

watch(
  [tenants, contentSourceChoices, sectionChoices],
  () => {
    if (!tenants.value.some((item) => item.id === tenantId.value)) tenantId.value = tenants.value[0]?.id ?? '';
    if (!contentSourceChoices.value.some((item) => item.value === contentSourceId.value))
      contentSourceId.value = contentSourceChoices.value[0]?.value ?? '';
    if (!sectionChoices.value.some((item) => item.value === pipelineId.value))
      pipelineId.value = sectionChoices.value[0]?.value ?? '';
  },
  { immediate: true },
);

function subscriberName(id: string) {
  return tenants.value.find((item) => item.id === id)?.name ?? texts.value.unnamed;
}
function followed(pipeline?: string) {
  const row = pipeline ? session.pipelineOf(pipeline) : undefined;
  return row
    ? {
        contentSourceId: row.contentSourceId,
        source: session.sourceName(row.contentSourceId),
        section: session.sectionLabel(row.id),
      }
    : undefined;
}
/** A section subscription whose section is not among the loaded ones: gone, or not read. */
const missingSectionWords = computed(() => {
  const { sourceGone, sectionLoading, sectionNotLoaded } = texts.value.subscriptions;
  if (isReadKnown(pipelineState.value)) return sourceGone;
  return pipelineState.value === ReadState.Loading ? sectionLoading : sectionNotLoaded;
});
/** What a subscription without a section follows: its selector, or its tags or keywords. */
function selectionWords({ type, name, rules }: SubscriptionModel) {
  const words = texts.value.subscriptions;
  if (type === SubscriptionType.Selector) return name ? words.selector(name) : words.selection;
  if (!rules.length) return words.selection;
  return type === SubscriptionType.Tag ? words.tags(rules.join(', ')) : words.keywords(rules.join(', '));
}
/** The posts a filter key narrows a subscription to: `tag:music` reads `only tag music`. */
function filterWords(filterKey?: string) {
  if (!filterKey) return undefined;
  const { onlyTag, only } = texts.value.subscriptions;
  return filterKey.startsWith(TagFilterPrefix)
    ? onlyTag(filterKey.slice(TagFilterPrefix.length))
    : only(filterKey.replace(':', ' '));
}
/** A subscription in one line: who takes it, how, which posts, and since when. */
function factsOf({ tenantId, modeType, filterKey, createdAtUtc }: SubscriptionModel) {
  return [
    subscriberName(tenantId),
    texts.value.subscriptions.modes[modeType],
    filterWords(filterKey),
    texts.value.since(dateOf(createdAtUtc)),
  ]
    .filter(Boolean)
    .join(' · ');
}
/** Whether the subscriber still reads and how far behind it is; nothing for one that receives no more. */
function lagOf({ status, lastReadAtUtc, pending, hasMorePending, oldestPendingAtUtc }: SubscriptionModel) {
  if (pending === undefined || status === SubscriptionStatus.Archived) return undefined;
  const words = texts.value.subscriptions;
  return [
    lastReadAtUtc ? words.readAt(agoOf(lastReadAtUtc)) : words.neverRead,
    pending ? words.waiting(pending, hasMorePending ?? false, agoOf(oldestPendingAtUtc)) : words.noneWaiting,
  ].join(' · ');
}
async function register() {
  if (await registerTenant(name.value.trim())) name.value = '';
}
function create() {
  void subscribe({ tenantId: tenantId.value, pipelineId: pipelineId.value });
}
</script>

<template>
  <div class="@container">
    <div v-if="props.section" class="mb-4 flex flex-wrap items-center justify-between gap-2">
      <p v-if="selectedSection" class="text-sm font-semibold">
        {{ session.sourceName(selectedSection.contentSourceId) }} · {{ session.sectionLabel(selectedSection.id) }}
      </p>
      <p v-else-if="isReadKnown(pipelineState)" class="text-sm text-muted-foreground">
        {{ texts.sectionUnavailable }}
      </p>
      <ReadFailure :what="texts.read.section" :state="pipelineState" :retry="session.refresh" />
      <ConsoleLink
        :to="{ kind: PlaceKind.Subscribers }"
        class="text-sm font-semibold text-primary hover:underline"
        :class="['relative', CoarseHitArea.After]"
      >
        {{ texts.all }}
      </ConsoleLink>
    </div>
    <div class="grid gap-6 @min-[54rem]:grid-cols-2">
      <Card :padding="Padding.Xl" class="min-w-0 self-start">
        <h2 class="text-lg font-semibold">{{ texts.title }}</h2>
        <p class="mt-1 text-sm text-muted-foreground">{{ texts.description }}</p>
        <ul v-if="visibleTenants.length" class="mt-4 divide-y divide-border" :aria-label="texts.title">
          <li v-for="tenant in visibleTenants" :key="tenant.id" class="flex items-center justify-between gap-3 py-3">
            <div class="min-w-0">
              <p class="truncate text-sm font-medium">{{ tenant.name }}</p>
              <p class="mt-1 text-xs text-muted-foreground">
                {{ tenant.slug }} · {{ texts.since(dateOf(tenant.createdAtUtc)) }}
              </p>
            </div>
            <InertPill>
              {{ texts.statuses[tenant.status] }}
            </InertPill>
          </li>
        </ul>
        <p
          v-else-if="visibleTenantState === ReadState.Loading"
          class="mt-4 text-sm text-muted-foreground"
          role="status"
        >
          {{ texts.loading }}
        </p>
        <p v-else-if="isReadKnown(visibleTenantState)" class="mt-4 text-sm text-muted-foreground">
          {{ props.section ? texts.noneInSection : texts.none }}
        </p>
        <ReadFailure
          :what="texts.read.subscribers"
          :state="visibleTenantState"
          :retry="session.refresh"
          class="mt-4"
          v-bind="{ 'data-subscribers-failed': '' }"
        />
        <form
          v-if="!props.section && arePermissionsKnown && can(ScfdScopeConstants.tenantsManage)"
          class="mt-5 flex flex-wrap items-end gap-3 border-t border-border pt-5"
          :aria-label="texts.register"
          @submit.prevent="register"
        >
          <label class="block min-w-0 flex-1 basis-28 space-y-2 text-sm">
            <span>{{ texts.newName }}</span>
            <TextInput v-model="name" :placeholder="texts.nameExample" :is-required="true" />
          </label>
          <Button :type="ButtonType.Submit" :variant="ButtonVariant.Outline" :is-loading="pending">
            {{ texts.registerButton }}
          </Button>
        </form>
      </Card>

      <Card :padding="Padding.Xl" class="@container min-w-0 self-start">
        <h2 class="text-lg font-semibold">{{ texts.subscriptions.title }}</h2>
        <p class="mt-1 text-sm text-muted-foreground">
          {{ texts.subscriptions.description }}
        </p>
        <ul
          v-if="visibleSubscriptions.length"
          class="mt-4 divide-y divide-border"
          :aria-label="texts.subscriptions.title"
        >
          <li
            v-for="subscription in visibleSubscriptions"
            :key="subscription.id"
            class="flex flex-wrap items-center justify-between gap-3 py-3"
          >
            <div class="min-w-0 flex-1 basis-64">
              <p class="text-sm font-medium">
                <ConsoleLink
                  v-if="followed(subscription.pipelineId)"
                  :to="{ kind: PlaceKind.Source, id: followed(subscription.pipelineId)!.contentSourceId }"
                  class="hover:underline"
                  :class="['relative', CoarseHitArea.After]"
                >
                  {{ followed(subscription.pipelineId)!.source }} · {{ followed(subscription.pipelineId)!.section }}
                </ConsoleLink>
                <span
                  v-else-if="!subscription.pipelineId"
                  v-bind="{ 'data-selection': '', title: subscription.schema }"
                >
                  {{ selectionWords(subscription) }}
                </span>
                <span v-else>{{ missingSectionWords }}</span>
              </p>
              <p class="mt-1 text-xs text-muted-foreground">
                {{ factsOf(subscription) }}
              </p>
              <p
                v-if="lagOf(subscription)"
                class="mt-1 text-xs text-muted-foreground"
                v-bind="{
                  'data-lag': '',
                  title: subscription.lastReadAtUtc && dateTimeOf(subscription.lastReadAtUtc),
                }"
              >
                {{ lagOf(subscription) }}
              </p>
            </div>
            <InertPill>
              {{ texts.subscriptions.statuses[subscription.status] }}
            </InertPill>
          </li>
        </ul>
        <p v-else-if="subscriptionState === ReadState.Loading" class="mt-4 text-sm text-muted-foreground" role="status">
          {{ texts.subscriptions.loading }}
        </p>
        <p v-else-if="isReadKnown(subscriptionState)" class="mt-4 text-sm text-muted-foreground">
          {{ props.section ? texts.subscriptions.noneInSection : texts.subscriptions.none }}
        </p>
        <ReadFailure
          :what="texts.read.subscriptions"
          :state="subscriptionState"
          :retry="session.refresh"
          class="mt-4"
          v-bind="{ 'data-subscriptions-failed': '' }"
        />
        <ReadFailure
          v-if="!props.section"
          :what="texts.read.sections"
          :state="pipelineState"
          :retry="session.refresh"
          class="mt-4"
        />
        <form
          v-if="!props.section && can(ScfdScopeConstants.subscriptionsManage)"
          class="mt-5 space-y-4 border-t border-border pt-5"
          :aria-label="texts.subscriptions.create"
          @submit.prevent="create"
        >
          <div class="grid gap-3 @min-[24rem]:grid-cols-3">
            <label class="block space-y-2 text-sm">
              <span>{{ texts.subscriptions.subscriber }}</span>
              <ChoicePicker
                v-model="tenantId"
                :choices="subscriberChoices"
                :label="texts.subscriptions.subscriber"
                :placeholder="texts.subscriptions.choose"
              />
            </label>
            <label class="block space-y-2 text-sm">
              <span>{{ texts.subscriptions.source }}</span>
              <ChoicePicker
                v-model="contentSourceId"
                :choices="contentSourceChoices"
                :label="texts.subscriptions.source"
                :placeholder="texts.subscriptions.choose"
              />
            </label>
            <label class="block space-y-2 text-sm">
              <span>{{ texts.subscriptions.section }}</span>
              <ChoicePicker
                v-model="pipelineId"
                :choices="sectionChoices"
                :label="texts.subscriptions.section"
                :placeholder="texts.subscriptions.choose"
              />
            </label>
          </div>
          <Button :type="ButtonType.Submit" :is-disabled="!pipelineId || !tenantId" :is-loading="pending">
            {{ texts.subscriptions.createButton }}
          </Button>
        </form>
      </Card>
    </div>
  </div>
</template>
