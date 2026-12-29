import { watch, type Ref } from 'vue';
import { createLanguagePreference } from '../../to-extract/foundation/i18n/LanguagePreference';
import { createLanguageTexts, type LanguageTextsSource } from '../../to-extract/foundation/i18n/LanguageTexts';
import { UiLanguageNames } from '../../to-extract/foundation/i18n/UiLanguage';
import { useDocumentLanguage } from '../../to-extract/foundation/i18n/UseDocumentLanguage';
import {
  consoleLanguage,
  ConsoleLanguage,
  loadConsoleLanguage,
  needTexts,
  showConsoleLanguage,
} from './ConsoleLanguage';
import { provideConsoleLocale } from './ConsoleLocale';

/** How long the first page waits for the kept language before it opens in English (milliseconds). @internal */
const StartWaitMs = 3000;

/** The languages as the SDK's account menu lists them, each named by itself. */
export const ConsoleLocales: readonly { readonly value: ConsoleLanguage; readonly label: string }[] = Object.values(
  ConsoleLanguage,
).map((value) => ({ value, label: UiLanguageNames[value].name }));

/** Defines the language of a host app that shares the console's. */
export interface HostLanguageOptions<TTexts extends object> {
  /** The storage key the reader's choice is kept under, one per app: `scfd.language`. */
  readonly storageKey: string;
  /** The host's own texts; English as they are, the others as a load of their own chunk. */
  readonly texts: Readonly<Record<ConsoleLanguage, LanguageTextsSource<TTexts>>>;
}

/** Represents the reader's language over a host app and the console in it. */
export interface HostLanguage<TTexts extends object> {
  /** The language kept for the next visit: the reader's choice, else the best of their browser's languages. */
  readonly choice: Readonly<Ref<ConsoleLanguage>>;
  /** The host's texts in the language on the screen. */
  texts(): TTexts;
  /** Shows the kept language, or English until a slow one is here, and follows other tabs; mount the app once it settles. */
  start(): Promise<void>;
  /** Shows a language and keeps it; `false` when its texts did not load, and the shown one stays. */
  choose(language: ConsoleLanguage): Promise<boolean>;
  /** Loads every language ahead of a click, for the moment the reader opens the choice. */
  preload(): void;
  /** Gives the page and the SDK components below the app's root the language; call it from the root's setup. */
  provide(): void;
}

/** Creates the language of a host app, one per page, since the console has one too. */
export function createHostLanguage<TTexts extends object>(options: HostLanguageOptions<TTexts>): HostLanguage<TTexts> {
  const choice = createLanguagePreference<ConsoleLanguage>({
    storageKey: options.storageKey,
    languages: Object.values(ConsoleLanguage),
    fallback: ConsoleLanguage.English,
  });
  const texts = createLanguageTexts(options.texts);
  needTexts(texts);
  return {
    choice,
    texts: () => texts.of(consoleLanguage()),
    async start() {
      watch(choice, (language) => void showConsoleLanguage(language), { flush: 'sync' });
      const shown = showConsoleLanguage(choice.value);
      let timer: ReturnType<typeof setTimeout> | undefined;
      await Promise.race([shown, new Promise((resolve) => (timer = setTimeout(resolve, StartWaitMs)))]);
      clearTimeout(timer);
    },
    async choose(language) {
      const isShown = await showConsoleLanguage(language);
      // A newer choice may have overtaken this one, and it keeps itself.
      if (isShown && consoleLanguage() === language) choice.value = language;
      return isShown;
    },
    preload() {
      // One that fails here says so when it is chosen.
      void Promise.allSettled(Object.values(ConsoleLanguage).map(loadConsoleLanguage));
    },
    provide() {
      provideConsoleLocale();
      useDocumentLanguage(consoleLanguage);
    },
  };
}
