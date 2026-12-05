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
} from '@wow-two-beta/fe/presentation/overlays';
import { useScfdConsole } from './ScfdConsole';
import { plural } from './PostSourceWords';

/**
 * A small dialog over the Sources page: the publishers whose channels or branches are sources, with how many sources
 * each holds. The list is read-only: setup declares publishers, and a source joins one on its Settings.
 */
defineOptions({ name: 'PostPublishersDialog' });
const props = defineProps<{ open: boolean }>();
const emit = defineEmits<{ 'update:open': [open: boolean] }>();
const { publishers, overviews } = useScfdConsole();

function countOf(postPublisherId: string) {
  return overviews.value.filter((source) => source.postPublisherId === postPublisherId).length;
}
</script>

<template>
  <Modal :open="props.open" @update:open="emit('update:open', $event)">
    <ModalContent :size="ModalSize.Md">
      <ModalHeader>
        <ModalTitle>Publishers</ModalTitle>
        <ModalDescription>
          A publisher collects its channels or branches in this workspace. Each source keeps its own posts and
          schedules.
        </ModalDescription>
        <ModalClose />
      </ModalHeader>
      <ModalBody class="space-y-5">
        <ul v-if="publishers.length" class="divide-y divide-border" aria-label="Publishers">
          <li
            v-for="publisher in publishers"
            :key="publisher.id"
            class="flex items-baseline justify-between gap-3 py-2.5"
          >
            <span class="min-w-0">
              <span class="block truncate text-sm font-semibold">{{ publisher.name }}</span>
              <span v-if="publisher.description" class="block truncate text-xs text-muted-foreground">
                {{ publisher.description }}
              </span>
            </span>
            <span class="shrink-0 text-xs tabular-nums text-muted-foreground">
              {{ plural(countOf(publisher.id), 'source') }}
            </span>
          </li>
        </ul>
        <p v-else class="text-sm text-muted-foreground">No publishers yet.</p>
      </ModalBody>
    </ModalContent>
  </Modal>
</template>
