import { createHostLanguage } from '@wod-sdk-beta/fe-scfd/admin';
import { EnglishShell, type ShellTexts } from './texts/EnglishShell';

/** The `localStorage` key the language lives under, beside `scfd.theme`. */
export const LanguageKey = 'scfd.language';

/** The reader's language, shared with the console's panels. */
export const shellLanguage = createHostLanguage<ShellTexts>({
  storageKey: LanguageKey,
  texts: {
    en: EnglishShell,
    ru: async () => (await import('./texts/RussianShell')).RussianShell,
    uz: async () => (await import('./texts/UzbekShell')).UzbekShell,
  },
});

/** The app's own texts in the language on the screen; read them where they are shown, never once at import. */
export const shellTexts = shellLanguage.texts;
