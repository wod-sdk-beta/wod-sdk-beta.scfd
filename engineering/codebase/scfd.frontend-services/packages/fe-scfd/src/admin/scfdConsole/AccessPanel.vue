<script setup lang="ts">
import { computed } from 'vue';
import { Padding } from '@wod-sdk-beta/fe/foundation/styles';
import { Card } from '@wod-sdk-beta/fe/presentation/display';
import { ScfdScopeConstants } from '../../contracts';
import { consoleTexts } from './ConsoleLanguage';
import { useScfdConsole } from './ScfdConsole';

/** The permissions a session can hold, in the order the server documents them. @internal */
const Scopes = [
  ScfdScopeConstants.pipelinesRead,
  ScfdScopeConstants.pipelinesRun,
  ScfdScopeConstants.pipelinesManage,
  ScfdScopeConstants.postsRead,
  ScfdScopeConstants.contentSourcesManage,
  ScfdScopeConstants.subscriptionsManage,
  ScfdScopeConstants.eventsRead,
  ScfdScopeConstants.tenantsManage,
] as const;

/** Who may do what: this session's permissions in words. */
defineOptions({ name: 'AccessPanel' });
const { can, canOperate, arePermissionsKnown } = useScfdConsole();
const texts = computed(() => consoleTexts().access);
const allowed = computed(() => Scopes.filter((scope) => can(scope)));
const denied = computed(() => Scopes.filter((scope) => !can(scope)));
</script>

<template>
  <div class="grid gap-6">
    <Card :padding="Padding.Xl" class="self-start" v-bind="{ 'aria-label': texts.title }">
      <h2 class="text-lg font-semibold">{{ texts.title }}</h2>
      <p class="mt-1 text-sm text-muted-foreground">
        {{ canOperate ? texts.operator : texts.subscriber }}
      </p>
      <p v-if="!arePermissionsKnown" class="mt-1 text-sm text-muted-foreground">
        {{ texts.unknown }}
      </p>
      <h3 v-if="arePermissionsKnown" class="mt-5 text-sm font-semibold">{{ texts.can }}</h3>
      <ul v-if="arePermissionsKnown" class="mt-2 space-y-1.5 text-sm" :aria-label="texts.allowed">
        <li v-for="scope in allowed" :key="scope" class="flex items-start gap-2">
          <svg width="16" height="16" viewBox="0 0 24 24" class="mt-0.5 shrink-0 text-success" aria-hidden="true">
            <path
              d="M5 12.5l4.5 4.5L19 7.5"
              fill="none"
              stroke="currentColor"
              stroke-width="2.2"
              stroke-linecap="round"
            />
          </svg>
          {{ texts.permissions[scope] }}
        </li>
        <li v-if="!allowed.length" class="text-muted-foreground">{{ texts.nothing }}</li>
      </ul>
      <template v-if="denied.length">
        <h3 class="mt-5 text-sm font-semibold">{{ texts.cannot }}</h3>
        <ul class="mt-2 space-y-1.5 text-sm text-muted-foreground" :aria-label="texts.denied">
          <li v-for="scope in denied" :key="scope" class="flex items-start gap-2">
            <svg width="16" height="16" viewBox="0 0 24 24" class="mt-0.5 shrink-0" aria-hidden="true">
              <path
                d="M7 7l10 10M17 7 7 17"
                fill="none"
                stroke="currentColor"
                stroke-width="2"
                stroke-linecap="round"
              />
            </svg>
            {{ texts.permissions[scope] }}
          </li>
        </ul>
      </template>
    </Card>
  </div>
</template>
