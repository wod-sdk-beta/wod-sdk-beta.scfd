import { computed, toValue, watch, type MaybeRefOrGetter } from 'vue';
import { useScfdConsole } from './ScfdConsole';

/** Shares what a source's reader declares with a view that shows it; the session reads it while the view is open. */
export function useContentSourceCapabilities(contentSourceId: MaybeRefOrGetter<string>) {
  const session = useScfdConsole();
  watch(
    () => toValue(contentSourceId),
    (id, _, onCleanup) => onCleanup(session.openCapabilities(id)),
    { immediate: true },
  );
  return {
    /** The last good answer; nothing until one landed. */
    capabilities: computed(() => session.capabilities.value[toValue(contentSourceId)]),
    /** Why the last read failed, or nothing. */
    error: computed(() => session.capabilityErrors.value[toValue(contentSourceId)]),
    retry: () => session.retryCapabilities(toValue(contentSourceId)),
  };
}
