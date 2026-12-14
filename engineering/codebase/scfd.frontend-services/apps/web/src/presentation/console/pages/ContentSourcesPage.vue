<script setup lang="ts">
import { computed, onBeforeUnmount } from 'vue';
import { useRoute, useRouter } from 'vue-router';
import {
  ContentSourcesFilter,
  ContentSourcesGallery,
  type ContentSourcesGalleryState,
} from '@wod-sdk-beta/fe-scfd/admin';
import { useGalleryView } from '../../../application/preferences/UseGalleryView';

/** The `active` query value that turns the active-only filter off. @internal */
const ActiveOffValue = '0';

/** How long scrolling waits before it writes the scroll position (ms). @internal */
const ScrollWriteDelayMs = 180;

/** Composes the shared Sources gallery in the remembered view; `#publisher-{id}` opens that publisher. */
defineOptions({ name: 'ContentSourcesPage' });
const props = defineProps<{ focusPublisher?: string }>();
const view = useGalleryView();
const route = useRoute();
const router = useRouter();
const browseState = computed<ContentSourcesGalleryState>(() => {
  const { q, status, active, closed, scroll } = route.query;
  const scrollTop = typeof scroll === 'string' ? Number(scroll) : 0;
  return {
    search: typeof q === 'string' ? q : '',
    filter: typeof status === 'string' ? status : ContentSourcesFilter.All,
    activeOnly: active !== ActiveOffValue,
    collapsed: [...new Set((Array.isArray(closed) ? closed : [closed]).filter((key): key is string => !!key))].sort(),
    scrollTop: Number.isSafeInteger(scrollTop) && scrollTop >= 0 ? scrollTop : 0,
  };
});
let scrollWrite: ReturnType<typeof setTimeout> | undefined;

function saveView(state: ContentSourcesGalleryState) {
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
        status: state.filter === ContentSourcesFilter.All ? undefined : state.filter,
        active: state.activeOnly ? undefined : ActiveOffValue,
        closed: state.collapsed.length ? [...state.collapsed] : undefined,
        scroll: state.scrollTop > 0 ? String(state.scrollTop) : undefined,
      },
    };
    if (router.resolve(target).fullPath !== route.fullPath) void router.replace(target);
  }
  if (searchChanged) replace();
  else scrollWrite = setTimeout(replace, ScrollWriteDelayMs);
}

onBeforeUnmount(() => clearTimeout(scrollWrite));
</script>

<template>
  <ContentSourcesGallery
    :view="view"
    :focus-publisher="props.focusPublisher"
    :browse-state="browseState"
    @update:browse-state="saveView"
  />
</template>
