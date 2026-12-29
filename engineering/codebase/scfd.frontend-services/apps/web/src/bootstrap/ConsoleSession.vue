<script setup lang="ts">
import { computed, shallowRef, watch } from 'vue';
import { RouterView, useRoute, useRouter } from 'vue-router';
import { createFeedbackBus, NoticeTone } from '@wod-sdk-beta/fe/feedback';
import { Button } from '@wod-sdk-beta/fe/presentation/actions';
import { FeedbackToastHost } from '@wod-sdk-beta/fe/presentation/feedback';
import {
  ScfdConsoleProvider,
  type ConsoleLanguage,
  type ConsoleNavigation,
  type ScfdConsole,
} from '@wod-sdk-beta/fe-scfd/admin';
import { ScfdScopeConstants } from '@wod-sdk-beta/fe-scfd/contracts';
import { useDemoConsole } from '../application/demo/UseDemoConsole';
import { useScfdIdentity } from '../application/identity/UseScfdIdentity';
import { shellLanguage, shellTexts } from '../application/language/ShellLanguage';
import { placeLocation } from '../application/navigation/ConsolePlaces';
import { useSystemStatus } from '../application/system/UseSystemStatus';
import DemoNotice from '../presentation/shell/DemoNotice.vue';
import SignedOutScreen from '../presentation/shell/SignedOutScreen.vue';
import AppLayout, { type ConsoleAccount } from './AppLayout.vue';

/** The console's layout route: binds Identity, the demo client and the service status into one console session. */
defineOptions({ name: 'ConsoleSession' });

const appVersion = __APP_VERSION__;
const route = useRoute();
const router = useRouter();
const { demo, session: demoSession, client: demoClient, reset: resetDemo } = useDemoConsole();
const identity = useScfdIdentity();
const { status, runningVersion } = useSystemStatus(!demo);
const feedback = createFeedbackBus();

watch([demoSession, identity.epoch], () => feedback.reset());

async function chooseLanguage(language: ConsoleLanguage) {
  if (await shellLanguage.choose(language)) return;
  feedback.notify({ tone: NoticeTone.Danger, title: shellTexts().session.languageNotLoaded });
}

/** Lets the shared panels link to this app's routes. */
const navigation: ConsoleNavigation = {
  router,
  href: (place) => router.resolve(placeLocation(place)).href,
  go: (place, opening) => void router[opening?.isReplacing ? 'replace' : 'push'](placeLocation(place)),
};

function localConnectionStorage() {
  if (demo || !['localhost', '127.0.0.1', '[::1]'].includes(window.location.hostname)) return;
  try {
    return window.sessionStorage;
  } catch {
    return undefined;
  }
}

const connectionStorage = localConnectionStorage();
const needsSignIn = computed(() => identity.identityEnabled.value && !identity.signedIn.value);
/** Where the reader was when the session ended, taken before the closing page drops its filters from the address. */
const returnPath = shallowRef('/');
watch(
  needsSignIn,
  (needed) => {
    if (needed) returnPath.value = route.fullPath;
  },
  { immediate: true, flush: 'sync' },
);
const signInPath = computed(() =>
  needsSignIn.value ? `/api/identity/sign-in?returnUrl=${encodeURIComponent(returnPath.value)}` : undefined,
);

/** What the session may do: everything in the demo, the Identity account's own permissions, else not known here. */
const permissions = computed(() => {
  if (demo) return Object.values(ScfdScopeConstants);
  return identity.identityEnabled.value ? identity.permissions.value : undefined;
});

/** Names who holds the session: the demo, the Identity account, or an API key. */
function account(session: ScfdConsole): ConsoleAccount {
  if (demo) return { name: shellTexts().account.demoName, description: shellTexts().account.demo };
  if (identity.identityEnabled.value)
    return {
      name: identity.accountName.value,
      description: identity.isOperator.value ? shellTexts().account.operator : shellTexts().account.member,
      onSignOut: identity.signOut,
      isBusy: identity.pending.value,
    };
  return {
    description: shellTexts().account.apiKey,
    signOutLabel: shellTexts().account.disconnect,
    onSignOut: () => {
      session.disconnect();
      feedback.reset();
    },
  };
}
</script>

<template>
  <FeedbackToastHost
    :bus="feedback"
    class="top-[calc(var(--frame-bar-height)+env(safe-area-inset-top,0px)+1rem)] right-[max(1rem,env(safe-area-inset-right,0px))] max-w-[calc(100dvw-2rem)] [&>*]:max-w-full"
  />
  <main v-if="!demo && !identity.ready.value" class="surface-ambient grid min-h-dvh place-items-center p-8">
    <div class="max-w-md space-y-4 rounded-2xl border border-border bg-card p-8">
      <h1 class="text-2xl font-semibold">SCFD</h1>
      <p :role="identity.message.value ? 'alert' : 'status'">
        {{ identity.message.value ?? shellTexts().session.loading }}
      </p>
      <Button v-if="identity.message.value" :is-loading="identity.pending.value" @click="identity.load">
        {{ shellTexts().session.again }}
      </Button>
    </div>
  </main>
  <ScfdConsoleProvider
    v-else
    :key="`${demoSession}:${identity.epoch.value}`"
    v-slot="{ session }"
    :client="demo ? demoClient : identity.client.value"
    :connection-managed="demo || identity.identityEnabled.value"
    :connection-storage="identity.identityEnabled.value ? undefined : connectionStorage"
    :permissions="permissions"
    :is-operator="demo ? true : identity.identityEnabled.value ? identity.isOperator.value : undefined"
    :local-worker-enabled="status?.isLocalWorkerEnabled"
    :navigation="navigation"
    :feedback="feedback"
    :language="shellLanguage.choice.value"
  >
    <AppLayout
      v-if="session.connected.value"
      :app-version="appVersion"
      :running-version="runningVersion"
      :api-version="status?.version"
      :account="account(session)"
      @choose-language="chooseLanguage"
    >
      <template v-if="demo" #notice><DemoNotice @reset="resetDemo" /></template>
      <RouterView />
    </AppLayout>
    <SignedOutScreen
      v-else
      :app-version="appVersion"
      :api-version="status?.version"
      :sign-in-path="signInPath"
      :connection-message="identity.message.value ?? undefined"
      @choose-language="chooseLanguage"
    />
  </ScfdConsoleProvider>
</template>
