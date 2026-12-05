<script setup lang="ts">
import { ref } from 'vue';
import { Button } from '@wow-two-beta/fe/presentation/actions';
import { TextInput } from '@wow-two-beta/fe/presentation/forms';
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
import { ButtonType } from '@wow-two-beta/fe/foundation/dom';

/**
 * A small dialog over the Sources page: the publishers whose channels or branches are sources, with how many sources
 * each holds, and, for an operator, a form that names a new one. A source joins a publisher on its Settings.
 */
defineOptions({ name: 'PostPublishersDialog' });
const props = defineProps<{ open: boolean }>();
const emit = defineEmits<{ 'update:open': [open: boolean] }>();
const { publishers, overviews, pending, canOperate, can, createPublisher } = useScfdConsole();
const name = ref('');
const description = ref('');

function countOf(postPublisherId: string) {
  return overviews.value.filter((source) => source.postPublisherId === postPublisherId).length;
}

async function create() {
  if (!name.value.trim()) return;
  if (await createPublisher(name.value, description.value)) {
    name.value = '';
    description.value = '';
  }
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
        <form
          v-if="canOperate && can('sources:manage')"
          class="space-y-3 border-t border-border pt-4"
          aria-label="New publisher"
          @submit.prevent="create"
        >
          <label class="block space-y-1.5 text-sm">
            <span class="font-medium">Name</span>
            <TextInput v-model="name" placeholder="Afisha" :is-required="true" maxlength="120" />
          </label>
          <label class="block space-y-1.5 text-sm">
            <span class="font-medium">Description (optional)</span>
            <TextInput v-model="description" placeholder="Event listings across Uzbekistan." maxlength="240" />
          </label>
          <Button :type="ButtonType.Submit" :is-loading="pending" :is-disabled="!name.trim()">Create publisher</Button>
        </form>
      </ModalBody>
    </ModalContent>
  </Modal>
</template>
