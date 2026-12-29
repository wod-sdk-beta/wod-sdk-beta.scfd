import { createLanguageTexts, type LanguageTexts } from '../../to-extract/foundation/i18n/LanguageTexts';
import { createLoadedLanguage } from '../../to-extract/foundation/i18n/LoadedLanguage';
import { UiLanguage, UiLanguageNames } from '../../to-extract/foundation/i18n/UiLanguage';
import { EnglishTexts, type ConsoleTexts } from './texts/EnglishTexts';

/** Defines the languages the console speaks. */
export const ConsoleLanguage = {
  /** Refers to English, in the main bundle. */
  English: UiLanguage.English,
  /** Refers to Russian. */
  Russian: UiLanguage.Russian,
  /** Refers to Uzbek in the Latin script. */
  Uzbek: UiLanguage.Uzbek,
} as const;

export type ConsoleLanguage = (typeof ConsoleLanguage)[keyof typeof ConsoleLanguage];

/** The console's texts; Russian and Uzbek are a chunk each, loaded when chosen. @internal */
const texts = createLanguageTexts<ConsoleLanguage, ConsoleTexts>({
  en: EnglishTexts,
  ru: async () => (await import('./texts/RussianTexts')).RussianTexts,
  uz: async () => (await import('./texts/UzbekTexts')).UzbekTexts,
});

/** The texts a language needs before it shows: the console's, and those of a host that shares its language. @internal */
const needed: LanguageTexts<ConsoleLanguage, object>[] = [texts];

/** One language a page, so a plain function reads it as a component does. @internal */
const shown = createLoadedLanguage<ConsoleLanguage>(ConsoleLanguage.English, needed);

/** The language on the screen; a view that reads it is drawn again in a new one. */
export function consoleLanguage(): ConsoleLanguage {
  return shown.language.value;
}

/** The texts of the language on the screen; read them where they are shown, never once at import. */
export function consoleTexts(): ConsoleTexts {
  return texts.of(consoleLanguage());
}

/** The locale the console writes dates and numbers by. */
export function consoleLocale(): string {
  return UiLanguageNames[consoleLanguage()].tag;
}

/** A table of texts that reads as a plain object and follows the language, for one other modules import by name. */
export function consoleTable<TTable extends object>(read: (texts: ConsoleTexts) => TTable): TTable {
  const table = () => read(consoleTexts());
  return new Proxy({} as TTable, {
    get: (_, key) => Reflect.get(table(), key),
    has: (_, key) => Reflect.has(table(), key),
    ownKeys: () => Reflect.ownKeys(table()),
    getOwnPropertyDescriptor(_, key) {
      const property = Reflect.getOwnPropertyDescriptor(table(), key);
      return property && { ...property, configurable: true };
    },
  });
}

/** Shows a language once its texts have loaded; `false` when they did not and the shown one stays. */
export const showConsoleLanguage = shown.show;

/** Loads the texts of a language ahead of its choice. */
export const loadConsoleLanguage = shown.load;

/** Makes a language show only once these texts have loaded too. */
export function needTexts(more: LanguageTexts<ConsoleLanguage, object>): void {
  needed.push(more);
}
