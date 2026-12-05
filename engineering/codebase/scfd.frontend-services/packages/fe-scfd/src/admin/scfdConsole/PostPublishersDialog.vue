<script setup lang="ts">
import { computed, ref, useId, watch } from 'vue';
import { Button } from '@wow-two-beta/fe/presentation/actions';
import { InputState, TextInput } from '@wow-two-beta/fe/presentation/forms';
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
import { existingPostPublisherWords, postPublisherKeyError } from './PostPublisherWords';
import { ButtonType } from '@wow-two-beta/fe/foundation/dom';

/**
 * A small dialog over the Sources page: the publishers whose channels or branches are sources, with how many sources
 * each holds, and, for an operator, a form that declares a new one under a typed name and key. A taken key or name
 * creates nothing: the form says which publisher holds it and keeps what was typed. A source joins a publisher on its
 * Settings.
 */
defineOptions({ name: 'PostPublishersDialog' });
const props = defineProps<{ open: boolean }>();
const emit = defineEmits<{ 'update:open': [open: boolean] }>();
const { publishers, overviews, pending, canOperate, can, createPublisher } = useScfdConsole();
const name = ref('');
const key = ref('');
const description = ref('');
/** What the last submit said when it created nothing. */
const existing = ref<string>();
const keyErrorId = useId();
const keyError = computed(() => postPublisherKeyError(key.value.trim()));
const canCreate = computed(() => !!name.value.trim() && !!key.value.trim() && !keyError.value);
watch([name, key], () => {
  existing.value = undefined;
});

function countOf(postPublisherId: string) {
  return overviews.value.filter((source) => source.postPublisherId === postPublisherId).length;
}

async function create() {
  if (!canCreate.value) return;
  existing.value = undefined;
  const declared = await createPublisher({ key: key.value, name: name.value, description: description.value });
  if (!declared) return;
  if (declared.isExisting) {
    existing.value = existingPostPublisherWords(declared.publisher);
    return;
  }
  name.value = '';
  key.value = '';
  description.value = '';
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
          <div class="space-y-1.5">
            <label class="block space-y-1.5 text-sm">
              <span class="font-medium">Key</span>
              <TextInput
                v-model="key"
                placeholder="afisha"
                :is-required="true"
                :state="keyError ? InputState.Invalid : InputState.Default"
                v-bind="{
                  autocapitalize: 'off',
                  autocomplete: 'off',
                  spellcheck: false,
                  'aria-invalid': keyError ? true : undefined,
                  'aria-describedby': keyError ? keyErrorId : undefined,
                }"
              />
            </label>
            <p v-if="keyError" :id="keyErrorId" class="text-sm text-destructive" role="alert">{{ keyError }}</p>
          </div>
          <label class="block space-y-1.5 text-sm">
            <span class="font-medium">Description (optional)</span>
            <TextInput v-model="description" placeholder="Event listings across Uzbekistan." maxlength="240" />
          </label>
          <p v-if="existing" class="text-sm font-medium wrap-anywhere" role="status">{{ existing }}</p>
          <Button :type="ButtonType.Submit" :is-loading="pending" :is-disabled="!canCreate">Create publisher</Button>
        </form>
      </ModalBody>
    </ModalContent>
  </Modal>
</template>
