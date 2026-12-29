/** Represents texts of which a reader loads only their own language. */
export interface LanguageTexts<TLanguage extends string, TTexts extends object> {
  /** The texts of a language; one that is not loaded yet is an error of the app. */
  of(language: TLanguage): TTexts;
  isLoaded(language: TLanguage): boolean;
  /** Loads a language once; a browser keeps a failed chunk until the page reloads. */
  load(language: TLanguage): Promise<void>;
}

/** Texts that ship in the main bundle, or the load of their own chunk. */
export type LanguageTextsSource<TTexts extends object> = TTexts | (() => Promise<TTexts>);

/** Creates texts by language; a source given as a function loads when its language is asked for. */
export function createLanguageTexts<TLanguage extends string, TTexts extends object>(
  sources: Readonly<Record<TLanguage, LanguageTextsSource<TTexts>>>,
): LanguageTexts<TLanguage, TTexts> {
  const loaded = new Map<TLanguage, TTexts>();
  for (const [language, source] of Object.entries(sources) as [TLanguage, LanguageTextsSource<TTexts>][])
    if (typeof source !== 'function') loaded.set(language, source);
  return {
    of(language) {
      const texts = loaded.get(language);
      if (!texts) throw new Error(`The texts in "${language}" are not loaded.`);
      return texts;
    },
    isLoaded: (language) => loaded.has(language),
    async load(language) {
      const source = sources[language];
      if (!loaded.has(language) && typeof source === 'function') loaded.set(language, await source());
    },
  };
}
