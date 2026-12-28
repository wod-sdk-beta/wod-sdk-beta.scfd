<script setup lang="ts">
import { computed, ref, watch } from 'vue';
import { Button, ButtonVariant } from '@wod-sdk-beta/fe/presentation/actions';
import { InertPill, Card } from '@wod-sdk-beta/fe/presentation/display';
import { TextInput } from '@wod-sdk-beta/fe/presentation/forms';
import {
  type SubscriptionModel,
  DeliveryModeType,
  SubscriptionStatus,
  SubscriptionType,
  ScfdScopeConstants,
} from '../../contracts';
import { ChoicePicker } from '../../to-extract/presentation/forms/choicePicker';
import ConsoleLink from './ConsoleLink.vue';
import { combinedState, isReadKnown } from './ConsoleRead';
import ReadFailure from './ReadFailure.vue';
import { useScfdConsole } from './ScfdConsole';
import { dateOf } from './DateWords';
import { CoarseHitArea, Padding } from '@wod-sdk-beta/fe/foundation/styles';
import { ButtonType } from '@wod-sdk-beta/fe/foundation/dom';
import { ReadState } from './ReadState';
import { PlaceKind } from './PlaceKind';

/** Who receives posts: the subscribers and their subscriptions, each naming the source and section, tag or keyword. */
defineOptions({ name: 'SubscribersPanel' });
const session = useScfdConsole();
const { tenants, tenantState, subscriptions, subscriptionState, pipelines, pipelineState } = session;
const { pending, can, arePermissionsKnown, registerTenant, subscribe } = session;
const props = defineProps<{ section?: string }>();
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
  return tenants.value.find((item) => item.id === id)?.name ?? 'Subscriber';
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
  if (isReadKnown(pipelineState.value)) return 'A source no longer in this workspace';
  return pipelineState.value === ReadState.Loading ? 'Loading its section…' : 'Its section could not be loaded';
});
/** What a subscription without a section follows: its selector, or its tags or keywords. */
function selectionWords({ type, name, rules }: SubscriptionModel) {
  if (type === SubscriptionType.Selector) return name ? `Selector · ${name}` : 'A selection of posts';
  if (!rules.length) return 'A selection of posts';
  return `${type === SubscriptionType.Tag ? 'Tag' : 'Keyword'} · ${rules.join(', ')}`;
}
/** The posts a filter key narrows a subscription to: `tag:music` reads `only tag music`. */
function filterWords(filterKey?: string) {
  return filterKey ? ` · only ${filterKey.replace(':', ' ')}` : '';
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
        This section is unavailable in the open workspace.
      </p>
      <ReadFailure what="The section" :state="pipelineState" :retry="session.refresh" />
      <ConsoleLink
        :to="{ kind: PlaceKind.Subscribers }"
        class="text-sm font-semibold text-primary hover:underline"
        :class="['relative', CoarseHitArea.After]"
      >
        All subscribers
      </ConsoleLink>
    </div>
    <div class="grid gap-6 @min-[54rem]:grid-cols-2">
      <Card :padding="Padding.Xl" class="min-w-0 self-start">
        <h2 class="text-lg font-semibold">Subscribers</h2>
        <p class="mt-1 text-sm text-muted-foreground">The products that receive posts.</p>
        <ul v-if="visibleTenants.length" class="mt-4 divide-y divide-border" aria-label="Subscribers">
          <li v-for="tenant in visibleTenants" :key="tenant.id" class="flex items-center justify-between gap-3 py-3">
            <div class="min-w-0">
              <p class="truncate text-sm font-medium">{{ tenant.name }}</p>
              <p class="mt-1 text-xs text-muted-foreground">
                {{ tenant.slug }} · since {{ dateOf(tenant.createdAtUtc) }}
              </p>
            </div>
            <InertPill>
              {{ tenant.status }}
            </InertPill>
          </li>
        </ul>
        <p
          v-else-if="visibleTenantState === ReadState.Loading"
          class="mt-4 text-sm text-muted-foreground"
          role="status"
        >
          Loading subscribers…
        </p>
        <p v-else-if="isReadKnown(visibleTenantState)" class="mt-4 text-sm text-muted-foreground">
          {{ props.section ? 'No subscribers follow this section.' : 'No subscribers yet.' }}
        </p>
        <ReadFailure
          what="The subscribers"
          :state="visibleTenantState"
          :retry="session.refresh"
          class="mt-4"
          v-bind="{ 'data-subscribers-failed': '' }"
        />
        <form
          v-if="!props.section && arePermissionsKnown && can(ScfdScopeConstants.tenantsManage)"
          class="mt-5 flex flex-wrap items-end gap-3 border-t border-border pt-5"
          aria-label="Register a subscriber"
          @submit.prevent="register"
        >
          <label class="block min-w-0 flex-1 space-y-2 text-sm">
            <span>New subscriber name</span>
            <TextInput v-model="name" placeholder="events" :is-required="true" />
          </label>
          <Button :type="ButtonType.Submit" :variant="ButtonVariant.Outline" :is-loading="pending">
            Register subscriber
          </Button>
        </form>
      </Card>

      <Card :padding="Padding.Xl" class="@container min-w-0 self-start">
        <h2 class="text-lg font-semibold">Subscriptions</h2>
        <p class="mt-1 text-sm text-muted-foreground">
          Which source and section, or which tag or keyword, each subscriber follows.
        </p>
        <ul v-if="visibleSubscriptions.length" class="mt-4 divide-y divide-border" aria-label="Subscriptions">
          <li
            v-for="subscription in visibleSubscriptions"
            :key="subscription.id"
            class="flex flex-wrap items-center justify-between gap-3 py-3"
          >
            <div class="min-w-0">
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
                {{ subscriberName(subscription.tenantId) }} ·
                {{ subscription.modeType === DeliveryModeType.Pull ? 'pulls its posts' : subscription.modeType
                }}{{ filterWords(subscription.filterKey) }} · since
                {{ dateOf(subscription.createdAtUtc) }}
              </p>
            </div>
            <InertPill>
              {{ subscription.status }}
            </InertPill>
          </li>
        </ul>
        <p v-else-if="subscriptionState === ReadState.Loading" class="mt-4 text-sm text-muted-foreground" role="status">
          Loading subscriptions…
        </p>
        <p v-else-if="isReadKnown(subscriptionState)" class="mt-4 text-sm text-muted-foreground">
          {{ props.section ? 'No active subscriptions to this section.' : 'No subscriptions in this workspace.' }}
        </p>
        <ReadFailure
          what="The subscriptions"
          :state="subscriptionState"
          :retry="session.refresh"
          class="mt-4"
          v-bind="{ 'data-subscriptions-failed': '' }"
        />
        <ReadFailure
          v-if="!props.section"
          what="The sections"
          :state="pipelineState"
          :retry="session.refresh"
          class="mt-4"
        />
        <form
          v-if="!props.section && can(ScfdScopeConstants.subscriptionsManage)"
          class="mt-5 space-y-4 border-t border-border pt-5"
          aria-label="Subscribe a subscriber"
          @submit.prevent="create"
        >
          <div class="grid gap-3 @min-[24rem]:grid-cols-3">
            <label class="block space-y-2 text-sm">
              <span>Subscriber</span>
              <ChoicePicker v-model="tenantId" :choices="subscriberChoices" label="Subscriber" placeholder="Choose" />
            </label>
            <label class="block space-y-2 text-sm">
              <span>Source</span>
              <ChoicePicker
                v-model="contentSourceId"
                :choices="contentSourceChoices"
                label="Source"
                placeholder="Choose"
              />
            </label>
            <label class="block space-y-2 text-sm">
              <span>Section</span>
              <ChoicePicker v-model="pipelineId" :choices="sectionChoices" label="Section" placeholder="Choose" />
            </label>
          </div>
          <Button :type="ButtonType.Submit" :is-disabled="!pipelineId || !tenantId" :is-loading="pending">
            Subscribe
          </Button>
        </form>
      </Card>
    </div>
  </div>
</template>
