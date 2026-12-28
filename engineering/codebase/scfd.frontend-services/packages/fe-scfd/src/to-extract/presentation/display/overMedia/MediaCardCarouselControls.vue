<script setup lang="ts">
import { CoarseHitArea } from '@wod-sdk-beta/fe/foundation/styles';
import { CarouselNavVariant, CarouselNext, CarouselPrev } from '@wod-sdk-beta/fe/presentation/display';
import { MediaCardReveal } from './OverMediaStyles';

/** A carousel's arrows in a `MediaCard`: glass over the photo, above the card's link, shown on hover or focus. */
defineOptions({ name: 'MediaCardCarouselControls', inheritAttrs: false });

const ArrowClass = `z-20 shadow ${MediaCardReveal} ${CoarseHitArea.After}`;
</script>

<template>
  <CarouselPrev :variant="CarouselNavVariant.Glass" v-bind="$attrs" :class="ArrowClass" />
  <CarouselNext :variant="CarouselNavVariant.Glass" v-bind="$attrs" :class="ArrowClass" />
</template>
