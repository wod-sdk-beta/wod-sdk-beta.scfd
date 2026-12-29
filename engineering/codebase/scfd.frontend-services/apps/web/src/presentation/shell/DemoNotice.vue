<script setup lang="ts">
import { Button, ButtonVariant } from '@wod-sdk-beta/fe/presentation/actions';
import { shellTexts } from '../../application/language/ShellLanguage';
import { Size } from '@wod-sdk-beta/fe/foundation/styles';

/** Says the console runs on synthetic data in this tab, and resets it. */
defineOptions({ name: 'DemoNotice' });
const emit = defineEmits<{ reset: [] }>();
</script>

<template>
  <aside
    :aria-label="shellTexts().demo.label"
    class="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-border bg-muted/60 px-4 py-2.5 text-sm"
  >
    <p>{{ shellTexts().demo.notice }}</p>
    <Button :size="Size.Sm" :variant="ButtonVariant.Ghost" @click="emit('reset')">{{ shellTexts().demo.reset }}</Button>
  </aside>
</template>
