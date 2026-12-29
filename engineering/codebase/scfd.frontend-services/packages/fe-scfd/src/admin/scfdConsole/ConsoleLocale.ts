import { computed, provide } from 'vue';
import { LocaleKey, resolveMessage, useLocale } from '@wod-sdk-beta/fe/foundation/i18n';
import { consoleLanguage, ConsoleLanguage, consoleLocale, consoleTexts } from './ConsoleLanguage';

/** Gives the SDK components below the caller the console's language; in English the host's own locale stays. */
export function provideConsoleLocale(): void {
  const outer = useLocale();
  provide(LocaleKey, {
    locale: computed(() => (consoleLanguage() === ConsoleLanguage.English ? outer.locale.value : consoleLocale())),
    t(key, vars, fallback) {
      const words = consoleTexts().sdk;
      return words ? resolveMessage(words, key, vars, fallback) : outer.t(key, vars, fallback);
    },
  });
}
