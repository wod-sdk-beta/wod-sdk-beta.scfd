<script lang="ts">
import { Padding } from '@wod-sdk-beta/fe/foundation/styles';
/** Each permission a session can hold, in the words an operator reads, in the order the server documents them. */
export const PermissionWords: readonly { readonly scope: string; readonly words: string }[] = [
  { scope: 'pipelines:read', words: 'See sources, their sections and collections' },
  { scope: 'pipelines:run', words: 'Start and cancel collections' },
  { scope: 'pipelines:manage', words: 'Change which sections are collected and how often' },
  { scope: 'posts:read', words: 'Read collected posts' },
  { scope: 'sources:manage', words: 'Name sources and file them under publishers' },
  { scope: 'subscriptions:manage', words: 'Subscribe a subscriber to a section' },
  { scope: 'events:read', words: 'Pull what a subscription delivers' },
  { scope: 'tenants:manage', words: 'Register subscribers' },
];
</script>

<script setup lang="ts">
import { computed } from 'vue';
import { Card } from '@wod-sdk-beta/fe/presentation/display';
import { useScfdConsole } from './ScfdConsole';

/** Who may do what: this session's permissions in words. */
defineOptions({ name: 'AccessPanel' });
const { can, isOperator } = useScfdConsole();
const allowed = computed(() => PermissionWords.filter((item) => can(item.scope)));
const denied = computed(() => PermissionWords.filter((item) => !can(item.scope)));
</script>

<template>
  <div class="grid gap-6">
    <Card :padding="Padding.Xl" class="self-start" v-bind="{ 'aria-label': 'This session' }">
      <h2 class="text-lg font-semibold">This session</h2>
      <p class="mt-1 text-sm text-muted-foreground">
        {{
          isOperator === undefined
            ? 'The server checks every action against what this connection may do.'
            : isOperator
              ? 'You operate SCFD: the shared pool is yours to change.'
              : 'You belong to a subscriber: operators run and change collections; your permissions cover the rest.'
        }}
      </p>
      <h3 class="mt-5 text-sm font-semibold">You can</h3>
      <ul class="mt-2 space-y-1.5 text-sm" aria-label="Allowed">
        <li v-for="item in allowed" :key="item.scope" class="flex items-start gap-2">
          <svg width="16" height="16" viewBox="0 0 24 24" class="mt-0.5 shrink-0 text-success" aria-hidden="true">
            <path
              d="M5 12.5l4.5 4.5L19 7.5"
              fill="none"
              stroke="currentColor"
              stroke-width="2.2"
              stroke-linecap="round"
            />
          </svg>
          {{ item.words }}
        </li>
        <li v-if="!allowed.length" class="text-muted-foreground">Nothing yet.</li>
      </ul>
      <template v-if="denied.length">
        <h3 class="mt-5 text-sm font-semibold">You cannot</h3>
        <ul class="mt-2 space-y-1.5 text-sm text-muted-foreground" aria-label="Not allowed">
          <li v-for="item in denied" :key="item.scope" class="flex items-start gap-2">
            <svg width="16" height="16" viewBox="0 0 24 24" class="mt-0.5 shrink-0" aria-hidden="true">
              <path
                d="M7 7l10 10M17 7 7 17"
                fill="none"
                stroke="currentColor"
                stroke-width="2"
                stroke-linecap="round"
              />
            </svg>
            {{ item.words }}
          </li>
        </ul>
      </template>
    </Card>
  </div>
</template>
