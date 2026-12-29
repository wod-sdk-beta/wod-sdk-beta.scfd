import { effectScope, nextTick, ref } from 'vue';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { createLanguagePreference, matchLanguage } from '../src/to-extract/foundation/i18n/LanguagePreference';
import { createLanguageTexts } from '../src/to-extract/foundation/i18n/LanguageTexts';
import { createLoadedLanguage } from '../src/to-extract/foundation/i18n/LoadedLanguage';
import { formatMoney, formatNumber } from '../src/to-extract/foundation/i18n/NumberFormatters';
import {
  countEnglish,
  countRussian,
  countUzbek,
  pluralFormOf,
  uzbekOrdinal,
} from '../src/to-extract/foundation/i18n/PluralForms';
import { RussianSdkMessages } from '../src/to-extract/foundation/i18n/RussianSdkMessages';
import { isUiLanguage, UiLanguage } from '../src/to-extract/foundation/i18n/UiLanguage';
import { useDocumentLanguage } from '../src/to-extract/foundation/i18n/UseDocumentLanguage';
import { UzbekSdkMessages } from '../src/to-extract/foundation/i18n/UzbekSdkMessages';

const languages = Object.values(UiLanguage);
/** The spaces a formatter picks, read as plain ones. */
const plain = (text: string) => text.replace(/[\u00a0\u202f]/g, ' ');

afterEach(() => localStorage.clear());

describe('createLanguageTexts', () => {
  it('holds bundled texts from the start and loads another language once', async () => {
    const loadRussian = vi.fn(async () => ({ hello: 'Привет' }));
    const texts = createLanguageTexts<UiLanguage, { hello: string }>({
      en: { hello: 'Hello' },
      ru: loadRussian,
      uz: async () => ({ hello: 'Salom' }),
    });
    expect(texts.of('en').hello).toBe('Hello');
    expect(texts.isLoaded('ru')).toBe(false);
    expect(() => texts.of('ru')).toThrow('not loaded');
    await texts.load('ru');
    await texts.load('ru');
    expect(texts.of('ru').hello).toBe('Привет');
    expect(loadRussian).toHaveBeenCalledOnce();
  });
});

describe('createLoadedLanguage', () => {
  const loading = (load: (language: UiLanguage) => Promise<void>) => {
    const loaded = new Set<UiLanguage>(['en']);
    return createLoadedLanguage<UiLanguage>('en', [
      {
        isLoaded: (language) => loaded.has(language),
        load: async (language) => {
          await load(language);
          loaded.add(language);
        },
      },
    ]);
  };

  it('keeps the shown language until the texts of the next are here', async () => {
    let arrive = () => {};
    const { language, show } = loading(() => new Promise((resolve) => (arrive = resolve)));
    const shown = show('ru');
    expect(language.value).toBe('en');
    arrive();
    await expect(shown).resolves.toBe(true);
    expect(language.value).toBe('ru');
  });

  it('shows loaded texts in the same tick', () => {
    const { language, show } = createLoadedLanguage<UiLanguage>('en', [{ isLoaded: () => true, load: vi.fn() }]);
    void show('uz');
    expect(language.value).toBe('uz');
  });

  it('keeps the shown language and says so when the texts do not load', async () => {
    const { language, show } = loading(() => Promise.reject(new Error('offline')));
    await expect(show('ru')).resolves.toBe(false);
    expect(language.value).toBe('en');
  });

  it('shows the last choice when an earlier one loads after it', async () => {
    const arrivals = new Map<UiLanguage, () => void>();
    const { language, show } = loading((next) => new Promise((resolve) => arrivals.set(next, resolve)));
    const [first, second] = [show('ru'), show('uz')];
    arrivals.get('uz')!();
    await second;
    arrivals.get('ru')!();
    await first;
    expect(language.value).toBe('uz');
  });
});

describe('createLanguagePreference', () => {
  it('takes the first wanted language the app has, by its primary subtag', () => {
    expect(matchLanguage(['de-DE', 'uz-Cyrl-UZ', 'ru'], languages, 'en')).toBe('uz');
    expect(matchLanguage(['de'], languages, 'en')).toBe('en');
    expect(matchLanguage([], languages, 'en')).toBe('en');
  });

  it('keeps a choice, ignores a stored value it does not know and follows another tab', async () => {
    const options = { storageKey: 'app.language', languages, fallback: UiLanguage.English, wanted: ['ru-RU'] };
    const scope = effectScope();
    const language = scope.run(() => createLanguagePreference(options))!;
    const again = () => scope.run(() => createLanguagePreference(options))!.value;
    expect(language.value).toBe('ru');
    expect(localStorage.length).toBe(0);
    language.value = 'uz';
    expect(again()).toBe('uz');
    const stored = localStorage.getItem('app.language')!.replace('uz', 'en');
    localStorage.setItem('app.language', stored);
    window.dispatchEvent(
      new StorageEvent('storage', { key: 'app.language', newValue: stored, storageArea: localStorage }),
    );
    await nextTick();
    expect(language.value).toBe('en');
    localStorage.setItem('app.language', stored.replace('en', 'de'));
    expect(again()).toBe('ru');
    scope.stop();
  });
});

describe('useDocumentLanguage', () => {
  it('keeps the page on the language shown and gives the old one back', () => {
    document.documentElement.lang = 'en';
    const tag = ref('ru');
    const scope = effectScope();
    scope.run(() => useDocumentLanguage(tag));
    expect(document.documentElement.lang).toBe('ru');
    tag.value = 'uz';
    expect(document.documentElement.lang).toBe('uz');
    scope.stop();
    expect(document.documentElement.lang).toBe('en');
  });
});

describe('plural forms', () => {
  it('follows the rules of each language, whatever the browser speaks', () => {
    const forms = (locale: string) =>
      [0, 1, 2, 5, 11, 14, 21, 22, 111, 1.5].map((count) => pluralFormOf(count, locale));
    expect(forms('ru-RU').join(' ')).toBe('many one few many many many one few many other');
    expect(new Set(forms('uz'))).toEqual(new Set(['other']));
    expect(forms('en-GB').filter((form) => form === 'one')).toHaveLength(1);
  });

  it('counts with the noun beside its number', () => {
    const days = [1, 2, 5, 21, 1.5, 1250].map((count) => plain(countRussian(count, 'день', 'дня', 'дней')));
    expect(days).toEqual(['1 день', '2 дня', '5 дней', '21 день', '1,5 дня', '1 250 дней']);
    expect(countUzbek(5, 'manba')).toBe('5\u00a0ta manba');
    expect(uzbekOrdinal(2, 'sahifa')).toBe('2\u2011sahifa');
    expect([countEnglish(1, 'day'), countEnglish(0, 'day'), countEnglish(2, 'city', 'cities')]).toEqual([
      '1 day',
      '0 days',
      '2 cities',
    ]);
  });
});

describe('numbers and money', () => {
  it('writes the separators of each language', () => {
    expect(formatNumber(12500.5, 'en-GB')).toBe('12,500.5');
    expect(plain(formatNumber(12500.5, 'ru-RU'))).toBe('12 500,5');
    expect(plain(formatNumber(12500.5, 'uz-Latn-UZ'))).toBe('12 500,5');
  });

  it('puts the currency where each language does, by the name its readers know', () => {
    expect(formatMoney(1250, 'USD', 'en-GB')).toBe('$1,250');
    expect(plain(formatMoney(1250000, 'UZS', 'ru-RU'))).toBe('1 250 000 сум');
    expect(plain(formatMoney(1250000, 'UZS', 'uz-Latn-UZ'))).toBe("1 250 000 so'm");
    expect(plain(formatMoney(12.5, 'USD', 'uz', 2))).toBe('12,5 $');
    expect(plain(formatMoney(5, 'KZT', 'uz'))).toBe('5 KZT');
  });
});

/** The SDK's own components, which ask for their words by key. */
const SdkComponents = import.meta.glob<string>('../node_modules/@wod-sdk-beta/fe/dist/presentation/**/*.vue.js', {
  query: '?raw',
  import: 'default',
  eager: true,
  exhaustive: true,
});

describe('the words of the SDK components', () => {
  it('leave out no word of a component they translate', () => {
    const translated = new Set(Object.keys(RussianSdkMessages));
    const components = new Set([...translated].map((key) => key.split('.')[0]));
    const asked = Object.values(SdkComponents)
      .flatMap((source) => [...source.matchAll(/\bt\(\s*"([A-Z]\w+\.\w+)"/g)])
      .map((match) => match[1]!)
      .filter((key) => components.has(key.split('.')[0]!));
    expect(asked).toContain('DataRegion.retry');
    expect([...new Set(asked)].filter((key) => !translated.has(key))).toEqual([]);
  });

  it('carry the same values in both languages', () => {
    const slots = (text: string) => (text.match(/\{\w+\}/g) ?? []).sort();
    for (const [key, russian] of Object.entries(RussianSdkMessages))
      expect(slots(UzbekSdkMessages[key as keyof typeof RussianSdkMessages]), key).toEqual(slots(russian));
  });
});

describe('isUiLanguage', () => {
  it('knows its own languages alone', () => {
    expect(['en', 'ru', 'uz', 'de', 'toString', 1].filter(isUiLanguage)).toEqual(['en', 'ru', 'uz']);
  });
});
