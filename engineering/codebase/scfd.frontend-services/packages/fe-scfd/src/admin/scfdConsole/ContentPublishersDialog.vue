<script setup lang="ts">
import {
  Modal,
  ModalBody,
  ModalClose,
  ModalContent,
  ModalDescription,
  ModalHeader,
  ModalTitle,
  ModalSize,
} from '@wod-sdk-beta/fe/presentation/overlays';
import { computed } from 'vue';
import { consoleTexts } from './ConsoleLanguage';
import { isReadKnown } from './ConsoleRead';
import ReadFailure from './ReadFailure.vue';
import { ReadState } from './ReadState';
import { useScfdConsole } from './ScfdConsole';

/** A small dialog over the Sources page: the publishers whose channels or branches are sources, read-only. */
defineOptions({ name: 'ContentPublishersDialog' });
const props = defineProps<{ open: boolean }>();
const emit = defineEmits<{ 'update:open': [open: boolean] }>();
const texts = computed(() => consoleTexts().sources);
const counts = computed(() => consoleTexts().shared.counts);
const { publishers, publisherState, overviews, refresh } = useScfdConsole();

function countOf(contentPublisherId: string) {
  return overviews.value.filter((source) => source.contentPublisherId === contentPublisherId).length;
}
</script>

<template>
  <Modal :open="props.open" @update:open="emit('update:open', $event)">
    <ModalContent :size="ModalSize.Md">
      <ModalHeader>
        <ModalTitle>{{ texts.publishers.title }}</ModalTitle>
        <ModalDescription>
          {{ texts.publishers.description }}
        </ModalDescription>
        <ModalClose />
      </ModalHeader>
      <ModalBody class="space-y-5">
        <ul v-if="publishers.length" class="divide-y divide-border" :aria-label="texts.publishers.title">
          <li
            v-for="publisher in publishers"
            :key="publisher.id"
            class="flex items-baseline justify-between gap-3 py-2.5"
          >
            <span class="min-w-0">
              <span class="block truncate text-sm font-semibold">{{ publisher.name }}</span>
              <span class="block truncate text-xs text-muted-foreground">
                {{ publisher.description }}
              </span>
            </span>
            <span class="shrink-0 text-xs tabular-nums text-muted-foreground">
              {{ counts.sources(countOf(publisher.id)) }}
            </span>
          </li>
        </ul>
        <p v-else-if="publisherState === ReadState.Loading" class="text-sm text-muted-foreground" role="status">
          {{ texts.publishers.loading }}
        </p>
        <p v-else-if="isReadKnown(publisherState)" class="text-sm text-muted-foreground">{{ texts.publishers.none }}</p>
        <ReadFailure :what="texts.read.publishers" :state="publisherState" :retry="refresh" />
      </ModalBody>
    </ModalContent>
  </Modal>
</template>
