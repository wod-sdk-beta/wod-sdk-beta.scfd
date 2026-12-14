<script setup lang="ts">
import { AvailableContentSources } from '@wod-sdk-beta/fe-scfd/admin';
import { useGalleryView } from '../../../application/preferences/UseGalleryView';

/** Composes the shared Available panel in the remembered Cards | Rows view; the frame's bar carries the switch. */
defineOptions({ name: 'AvailablePage' });
const view = useGalleryView();
</script>

<template>
  <AvailableContentSources :view="view" />
</template>
