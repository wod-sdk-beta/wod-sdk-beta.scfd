import { onScopeDispose, toValue, watchEffect, type MaybeRefOrGetter } from 'vue';

/** Keeps `<html lang>` on the language shown; for an app's root, since a page has one language of its own. */
export function useDocumentLanguage(tag: MaybeRefOrGetter<string>): void {
  const root = document.documentElement;
  const before = root.lang;
  // Synchronous, so no reader hears new words by the rules of the old language.
  watchEffect(() => (root.lang = toValue(tag)), { flush: 'sync' });
  onScopeDispose(() => (root.lang = before));
}
