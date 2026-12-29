<script setup lang="ts">
import { AccountMenu } from '@wod-sdk-beta/fe/presentation/nav';
import { ConsoleLocales, consoleLanguage, ScfdConnectPanel, type ConsoleLanguage } from '@wod-sdk-beta/fe-scfd/admin';
import { shellLanguage, shellTexts } from '../../application/language/ShellLanguage';
import ScfdLogo from './ScfdLogo.vue';

/** The screen outside the frame while the console is not connected: sign-in, the key form, or connecting. */
defineOptions({ name: 'SignedOutScreen' });
const props = defineProps<{
  appVersion: string;
  apiVersion?: string;
  signInPath?: string;
  connectionMessage?: string;
}>();
const emit = defineEmits<{ chooseLanguage: [language: ConsoleLanguage] }>();
</script>

<template>
  <main class="surface-ambient flex min-h-dvh flex-col items-center justify-center gap-8 p-6">
    <!-- Outside the frame there is no account menu, so the language has its own. -->
    <AccountMenu
      class="absolute top-4 right-4"
      :locales="ConsoleLocales"
      :locale="consoleLanguage()"
      :show-appearance="false"
      @update:locale="emit('chooseLanguage', $event as ConsoleLanguage)"
      @update:open="$event && shellLanguage.preload()"
    />
    <!-- 38px draws the symbol and lettering as large as the 28px-high horizontal logo did. -->
    <ScfdLogo class="h-9.5" />
    <ScfdConnectPanel :sign-in-path="props.signInPath" :connection-message="props.connectionMessage" />
    <p class="flex flex-wrap items-center justify-center gap-3 font-mono text-xs text-muted-foreground">
      <span :aria-label="shellTexts().versions.appVersion" :title="props.appVersion">
        app {{ props.appVersion.split('+')[0] }}
      </span>
      <span v-if="props.apiVersion" :aria-label="shellTexts().versions.apiVersion" :title="props.apiVersion">
        api {{ props.apiVersion.split('+')[0] }}
      </span>
    </p>
  </main>
</template>
