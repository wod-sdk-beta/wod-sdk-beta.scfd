<script setup lang="ts">
import { ref } from 'vue';
import { Button, ButtonVariant } from '@wod-sdk-beta/fe/presentation/actions';
import { Card } from '@wod-sdk-beta/fe/presentation/display';
import { PasswordInput } from '@wod-sdk-beta/fe/presentation/forms';
import { ConnectTexts } from './texts/connect/ConnectTexts';
import { SharedTexts } from './texts/shared/SharedTexts';
import { useScfdConsole } from './ScfdConsole';
import { ButtonType } from '@wod-sdk-beta/fe/foundation/dom';

/** The signed-out card: Identity sign-in, the host's message or an API key form; may offer **Retry**. */
defineOptions({ name: 'ScfdConnectPanel' });
const props = defineProps<{
  /** Identity's sign-in address; with it the card offers sign-in instead of a key form. */
  signInPath?: string;
  /** Why the console is not connected, from the embedding app. */
  connectionMessage?: string;
}>();
const { connecting, connectFailed, connectionManaged, hasConnectionStorage, pending, failure, connect, retryConnect } =
  useScfdConsole();
const texts = ConnectTexts;
const key = ref('');

/** The key stays typed, so a connect that failed is sent again as it is; connecting removes the card. */
async function submit() {
  await connect(key.value);
}
</script>

<template>
  <Card class="w-full max-w-xl p-7 sm:p-9">
    <p v-if="connecting" role="status">{{ texts.connecting }}</p>
    <template v-else>
      <p class="text-xs font-semibold uppercase tracking-[0.2em] text-primary">{{ texts.tagline }}</p>
      <h1 class="mt-3 text-2xl font-semibold">{{ props.signInPath ? texts.signInTitle : texts.connectTitle }}</h1>
      <p class="mt-2 text-sm leading-relaxed text-muted-foreground">
        {{ texts.description }}
      </p>
      <p
        v-if="failure"
        class="mt-5 rounded-xl border border-destructive/25 bg-card p-4 text-sm text-destructive"
        role="alert"
      >
        {{ failure }}
      </p>
      <a
        v-if="props.signInPath"
        :href="props.signInPath"
        class="mt-7 inline-flex rounded-lg bg-primary px-5 py-3 text-sm font-medium text-primary-foreground"
      >
        {{ texts.signIn }}
      </a>
      <p v-if="props.signInPath && props.connectionMessage" class="mt-4 text-sm" role="status">
        {{ props.connectionMessage }}
      </p>
      <div v-if="!props.signInPath && connectionManaged" class="mt-7 flex flex-wrap items-center gap-3 text-sm">
        <p v-if="props.connectionMessage || !connectFailed">
          {{ props.connectionMessage ?? texts.managed }}
        </p>
        <Button v-if="connectFailed" :variant="ButtonVariant.Outline" :is-loading="pending" @click="retryConnect">
          {{ SharedTexts.retry }}
        </Button>
      </div>
      <form v-else-if="!props.signInPath" class="mt-7 space-y-4" @submit.prevent="submit">
        <label class="block space-y-2 text-sm">
          <span>{{ texts.apiKey }}</span>
          <PasswordInput v-model="key" autocomplete="off" placeholder="hv_…" :has-toggle="false" :is-required="true" />
        </label>
        <Button :type="ButtonType.Submit" class="w-full" :is-loading="pending">{{ texts.connect }}</Button>
      </form>
      <p v-if="!connectionManaged" class="mt-4 text-xs text-muted-foreground">
        {{ hasConnectionStorage ? texts.keyKept : texts.keyInMemory }}
      </p>
    </template>
  </Card>
</template>
