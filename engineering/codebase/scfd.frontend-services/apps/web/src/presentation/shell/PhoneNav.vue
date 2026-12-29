<script setup lang="ts">
import { computed, shallowRef, watch } from 'vue';
import { RouterLink, useRoute } from 'vue-router';
import { BottomNavMenu, BottomNavMenuItem } from '@wod-sdk-beta/fe/presentation/nav';
import { Drawer, DrawerContent, DrawerTitle } from '@wod-sdk-beta/fe/presentation/overlays';
import { shellTexts } from '../../application/language/ShellLanguage';
import ConsoleIcon from './ConsoleIcon.vue';
import ConsoleNav from './ConsoleNav.vue';
import { ConsoleSections, PhoneDestinationRoutes, destinationOf } from './ConsoleDestinations';
import { NavbarVariant } from '@wod-sdk-beta/fe/presentation/layout';
import { Side } from '@wod-sdk-beta/fe/foundation/styles';

/** The phone's navigation: a bottom bar and a More tab that opens a bottom sheet holding the full sidebar. */
defineOptions({ name: 'PhoneNav' });
const route = useRoute();
const isMoreOpen = shallowRef(false);
const current = computed(() => destinationOf(String(route.name ?? ''))?.destination.route);
const isMoreCurrent = computed(
  () => !(PhoneDestinationRoutes as readonly (string | undefined)[]).includes(current.value),
);
const items = computed(() =>
  PhoneDestinationRoutes.map((name) => {
    const destination = ConsoleSections.flatMap((section) => section.destinations).find((item) => item.route === name);
    const label = destination?.phoneLabel ?? destination?.label ?? name;
    return { name, label, icon: destination?.icon ?? 'home' } as const;
  }),
);

/** Closes the sheet when a link inside it was clicked. @internal */
function onSheetClick(event: MouseEvent) {
  if (event.target instanceof Element && event.target.closest('a')) isMoreOpen.value = false;
}

watch(
  () => route.path,
  () => {
    isMoreOpen.value = false;
  },
);
</script>

<template>
  <BottomNavMenu :is-fixed="false" v-bind="{ 'aria-label': shellTexts().nav.label }" :variant="NavbarVariant.Glass">
    <BottomNavMenuItem
      v-for="item in items"
      :key="item.name"
      as-child
      class="px-0.5 max-[22.5rem]:text-[11px]"
      :is-active="current === item.name"
    >
      <template #icon><ConsoleIcon :name="item.icon" :size="20" /></template>
      <RouterLink :to="{ name: item.name }">{{ item.label }}</RouterLink>
    </BottomNavMenuItem>
    <BottomNavMenuItem as-child class="px-0.5 max-[22.5rem]:text-[11px]" :is-active="isMoreCurrent">
      <template #icon><ConsoleIcon name="more" :size="20" /></template>
      <button type="button" aria-haspopup="dialog" @click="isMoreOpen = true">{{ shellTexts().nav.more }}</button>
    </BottomNavMenuItem>
  </BottomNavMenu>
  <Drawer :open="isMoreOpen" :side="Side.Bottom" @update:open="isMoreOpen = $event">
    <DrawerContent>
      <DrawerTitle class="sr-only">{{ shellTexts().nav.phone }}</DrawerTitle>
      <div class="max-h-[80vh] overflow-y-auto" v-bind="{ 'data-sidebar-drawer': '' }" @click="onSheetClick">
        <ConsoleNav :collapsed="false" />
      </div>
    </DrawerContent>
  </Drawer>
</template>
