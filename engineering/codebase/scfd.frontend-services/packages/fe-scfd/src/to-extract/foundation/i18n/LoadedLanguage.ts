import { shallowReadonly, shallowRef, type Ref } from 'vue';
import type { LanguageTexts } from './LanguageTexts';

/** Represents the language on the screen, which changes only once its texts are here. */
export interface LoadedLanguage<TLanguage extends string> {
  readonly language: Readonly<Ref<TLanguage>>;
  /** Shows a language once its texts have loaded; `false` when they did not and it is still the one asked for. */
  show(language: TLanguage): Promise<boolean>;
  /** Loads the texts of a language without showing it. */
  load(language: TLanguage): Promise<void>;
}

/** Creates the shown language over the texts it needs; `initial` is one whose texts are loaded. */
export function createLoadedLanguage<TLanguage extends string>(
  initial: TLanguage,
  texts: readonly Pick<LanguageTexts<TLanguage, object>, 'isLoaded' | 'load'>[],
): LoadedLanguage<TLanguage> {
  const shown = shallowRef(initial) as Ref<TLanguage>;
  let wanted = initial;
  const load = async (language: TLanguage) => void (await Promise.all(texts.map((one) => one.load(language))));
  return {
    language: shallowReadonly(shown),
    load,
    async show(language) {
      wanted = language;
      try {
        // Loaded texts show in the same tick, so the page is never drawn once in the old language.
        if (!texts.every((one) => one.isLoaded(language))) await load(language);
      } catch {
        if (wanted !== language) return true;
        wanted = shown.value;
        return false;
      }
      if (wanted === language) shown.value = language;
      return true;
    },
  };
}
