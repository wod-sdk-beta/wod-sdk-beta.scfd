import { createPersistentRef } from '@wod-sdk-beta/fe/foundation/storage';
import type { Ref } from 'vue';
import { primaryLanguageOf } from './UiLanguage';

/** Defines which languages a reader may choose and where the choice is kept. */
export interface LanguagePreferenceOptions<TLanguage extends string> {
  /** The storage key the choice is kept under, one per app. */
  readonly storageKey: string;
  readonly languages: readonly TLanguage[];
  /** The language of a reader who asks for none of them. */
  readonly fallback: TLanguage;
  /** The reader's languages, best first. Default the browser's. */
  readonly wanted?: readonly string[];
}

/** The first wanted language the app is written in, by its primary subtag, else the fallback. */
export function matchLanguage<TLanguage extends string>(
  wanted: readonly string[],
  languages: readonly TLanguage[],
  fallback: TLanguage,
): TLanguage {
  for (const tag of wanted) {
    const match = languages.find((language) => language === primaryLanguageOf(tag));
    if (match) return match;
  }
  return fallback;
}

/** Creates the reader's language: the kept choice, else the best of their languages; other tabs follow a choice. */
export function createLanguagePreference<TLanguage extends string>(
  options: LanguagePreferenceOptions<TLanguage>,
): Ref<TLanguage> {
  const { storageKey, languages, fallback, wanted = globalThis.navigator?.languages ?? [] } = options;
  return createPersistentRef<TLanguage>(storageKey, matchLanguage(wanted, languages, fallback), {
    decode: (stored) => languages.find((language) => language === stored),
  });
}
