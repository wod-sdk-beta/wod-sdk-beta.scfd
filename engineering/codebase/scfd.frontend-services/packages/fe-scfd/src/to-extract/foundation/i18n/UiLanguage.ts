/** Defines the languages a product is written in. */
export const UiLanguage = {
  /** Refers to English, the language every text is first written in. */
  English: 'en',
  /** Refers to Russian. */
  Russian: 'ru',
  /** Refers to Uzbek in the Latin script. */
  Uzbek: 'uz',
} as const;

export type UiLanguage = (typeof UiLanguage)[keyof typeof UiLanguage];

/** How a language names itself. */
export interface UiLanguageName {
  /** The language's own name for itself: `Русский`. */
  readonly name: string;
  /** The BCP 47 tag its dates and numbers are written by. */
  readonly tag: string;
}

/** The languages in the order a picker lists them, each named by itself. */
export const UiLanguageNames: Readonly<Record<UiLanguage, UiLanguageName>> = {
  en: { name: 'English', tag: 'en-GB' },
  ru: { name: 'Русский', tag: 'ru-RU' },
  uz: { name: "O'zbekcha", tag: 'uz-Latn-UZ' },
};

/** Whether a value names a language of the set. */
export function isUiLanguage(value: unknown): value is UiLanguage {
  return typeof value === 'string' && Object.hasOwn(UiLanguageNames, value);
}

/** The first subtag of a language tag, in lower case: `uz-Latn-UZ` gives `uz`. */
export function primaryLanguageOf(tag: string) {
  return tag.split('-', 1)[0]!.toLowerCase();
}
