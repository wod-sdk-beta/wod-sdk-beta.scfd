<script setup lang="ts">
import { ToggleGroup, ToggleInput, ToggleGroupVariant } from '@wod-sdk-beta/fe/presentation/forms';
import { GalleryView } from '@wod-sdk-beta/fe-scfd/admin';
import { ShellTexts } from '../../application/texts/ShellTexts';
import { useGalleryView } from '../../application/preferences/UseGalleryView';
import ConsoleIcon from './ConsoleIcon.vue';
import { Size } from '@wod-sdk-beta/fe/foundation/styles';

/** The bar's Cards | Rows switch for the galleries — Sources and a source's Posts — remembered as one choice. */
defineOptions({ name: 'GalleryViewSwitch' });
const view = useGalleryView();

function choose(value: unknown) {
  if (value === GalleryView.Cards || value === GalleryView.Rows) view.value = value;
}
</script>

<template>
  <ToggleGroup
    :variant="ToggleGroupVariant.Segmented"
    :aria-label="ShellTexts.view.label"
    :model-value="view"
    class="shrink-0"
    @update:model-value="choose"
  >
    <ToggleInput value="cards" :size="Size.Sm">
      <ConsoleIcon name="cards" :size="14" />
      <span class="ml-1 max-sm:sr-only">{{ ShellTexts.view.cards }}</span>
    </ToggleInput>
    <ToggleInput value="rows" :size="Size.Sm">
      <ConsoleIcon name="rows" :size="14" />
      <span class="ml-1 max-sm:sr-only">{{ ShellTexts.view.rows }}</span>
    </ToggleInput>
  </ToggleGroup>
</template>
