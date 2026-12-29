<script setup lang="ts">
import { watch } from 'vue';
import { NoticeTone, type FeedbackBus } from '@wod-sdk-beta/fe/feedback';
import type { ScfdClient } from '../../kit';
import { ConsoleLanguage, consoleTexts, showConsoleLanguage } from './ConsoleLanguage';
import { provideConsoleLocale } from './ConsoleLocale';
import { createScfdConsole, provideScfdConsole, type ConsoleNavigation, type ScfdConsole } from './ScfdConsole';

/** Opens one console session and shares it with every SCFD panel inside; key it to start a fresh session. */
defineOptions({ name: 'ScfdConsoleProvider' });
const props = withDefaults(
  defineProps<{
    /** The connected client; without one the console waits for an API key or a sign-in. */
    client?: ScfdClient;
    /** The embedding app owns the connection: no key form and no disconnect. */
    connectionManaged?: boolean;
    /** Where an opted-in local tab keeps its key between reloads. */
    connectionStorage?: Storage;
    /** The signed-in scopes; omitted, every action shows and the server decides. */
    permissions?: readonly string[];
    /** Whether the signed-in account operates SCFD. */
    isOperator?: boolean;
    /** Whether this server runs a capture worker. */
    localWorkerEnabled?: boolean;
    /** Resolves and opens console places in the host app. */
    navigation?: ConsoleNavigation;
    /** Sends action and refresh notices to the host's feedback bus. */
    feedback?: FeedbackBus;
    /** How often the pool refreshes, in milliseconds. */
    refreshIntervalMs?: number;
    /** The language of the console, one per page; a new one shows once its texts have loaded. */
    language?: ConsoleLanguage;
  }>(),
  {
    client: undefined,
    connectionManaged: undefined,
    connectionStorage: undefined,
    permissions: undefined,
    isOperator: undefined,
    localWorkerEnabled: undefined,
    navigation: undefined,
    feedback: undefined,
    refreshIntervalMs: undefined,
    language: ConsoleLanguage.English,
  },
);
defineSlots<{ default(props: { session: ScfdConsole }): unknown }>();
const session = createScfdConsole(props);
provideScfdConsole(session);
provideConsoleLocale();
watch(
  () => props.language,
  async (language) => {
    if (await showConsoleLanguage(language)) return;
    const title = () => consoleTexts().shared.languageNotLoaded;
    if (props.feedback) props.feedback.notify({ tone: NoticeTone.Danger, title: title() });
    else session.failure.value = title;
  },
  { immediate: true },
);
</script>

<template>
  <slot :session="session"></slot>
</template>
