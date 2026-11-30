<script setup lang="ts">
import { computed, onBeforeUnmount } from 'vue';
import { useRoute, useRouter } from 'vue-router';
import { SourcesGallery, type SourcesGalleryState } from '@wow-two-beta/fe-harvest/admin';
import { useGalleryView } from '../../../application/preferences/UseGalleryView';

/** Composes the shared Sources gallery in the remembered view; `#group-{id}` opens that group. */
defineOptions({ name: 'SourcesPage' });
const props = defineProps<{ focusGroup?: string }>();
const view = useGalleryView();
const route = useRoute();
const router = useRouter();
const browseState = computed<SourcesGalleryState>(() => {
  const { q, status, active, closed, scroll } = route.query;
  const scrollTop = typeof scroll === 'string' ? Number(scroll) : 0;
  return {
    search: typeof q === 'string' ? q : '',
    filter: typeof status === 'string' ? status : 'all',
    activeOnly: active !== '0',
    collapsed: [...new Set((Array.isArray(closed) ? closed : [closed]).filter((key): key is string => !!key))].sort(),
    scrollTop: Number.isSafeInteger(scrollTop) && scrollTop >= 0 ? scrollTop : 0,
  };
});
let scrollWrite: ReturnType<typeof setTimeout> | undefined;

function saveView(state: SourcesGalleryState) {
  clearTimeout(scrollWrite);
  const path = route.path;
  const searchChanged =
    JSON.stringify({ ...state, scrollTop: 0 }) !== JSON.stringify({ ...browseState.value, scrollTop: 0 });
  function replace() {
    if (route.path !== path) return;
    const target = {
      path,
      hash: route.hash,
      query: {
        ...route.query,
        q: state.search || undefined,
        status: state.filter === 'all' ? undefined : state.filter,
        active: state.activeOnly ? undefined : '0',
        closed: state.collapsed.length ? [...state.collapsed] : undefined,
        scroll: state.scrollTop > 0 ? String(state.scrollTop) : undefined,
      },
    };
    if (router.resolve(target).fullPath !== route.fullPath) void router.replace(target);
  }
  if (searchChanged) replace();
  else scrollWrite = setTimeout(replace, 180);
}

onBeforeUnmount(() => clearTimeout(scrollWrite));
</script>

<template>
  <SourcesGallery
    :view="view"
    :focus-group="props.focusGroup"
    :browse-state="browseState"
    @update:browse-state="saveView"
  />
</template>
