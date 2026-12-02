<script setup lang="ts">
import { ToggleGroup, ToggleInput, ToggleGroupVariant } from '@wow-two-beta/fe/presentation/forms';
import { GalleryView } from '@wow-two-beta/fe-scfd/admin';
import { useGalleryView } from '../../application/preferences/UseGalleryView';
import ConsoleIcon from './ConsoleIcon.vue';
import { Size } from '@wow-two-beta/fe/foundation/styles';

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
    aria-label="View"
    :model-value="view"
    class="shrink-0"
    @update:model-value="choose"
  >
    <ToggleInput value="cards" :size="Size.Sm">
      <ConsoleIcon name="cards" :size="14" />
      <span class="ml-1 max-sm:sr-only">Cards</span>
    </ToggleInput>
    <ToggleInput value="rows" :size="Size.Sm">
      <ConsoleIcon name="rows" :size="14" />
      <span class="ml-1 max-sm:sr-only">Rows</span>
    </ToggleInput>
  </ToggleGroup>
</template>
