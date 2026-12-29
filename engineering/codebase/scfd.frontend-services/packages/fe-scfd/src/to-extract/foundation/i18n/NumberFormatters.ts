import { createLocaleFormatters } from '@wod-sdk-beta/fe/foundation/i18n';
import { primaryLanguageOf } from './UiLanguage';

/** The locale whose separators Uzbek shares, since Chrome has no Uzbek data and writes English ones. @internal */
const UzbekNumberLocale = 'ru-RU';

/** The languages that write a currency after the sum, with the names their readers know. @internal */
const CurrencyUnits: Readonly<Record<string, Readonly<Record<string, string>>>> = {
  ru: { UZS: 'сум', USD: '$', EUR: '€', RUB: '₽' },
  uz: { UZS: "so'm", USD: '$', EUR: '€', RUB: '₽' },
};

/** The locale `Intl` writes the digits of a language by. */
export function numberLocaleOf(locale: string) {
  return primaryLanguageOf(locale) === 'uz' ? UzbekNumberLocale : locale;
}

/** A number with the separators of its language: `12,500.5` in English, `12 500,5` in Russian and Uzbek. */
export function formatNumber(value: number, locale: string, options?: Intl.NumberFormatOptions) {
  return createLocaleFormatters(numberLocaleOf(locale)).number(value, options);
}

/** A sum with its currency: `$1,250` in English, `1 250 $` in Russian, `1 250 so'm` in Uzbek; whole sums by default. */
export function formatMoney(amount: number, currency: string, locale: string, maximumFractionDigits = 0) {
  const units = CurrencyUnits[primaryLanguageOf(locale)];
  const digits = { maximumFractionDigits, minimumFractionDigits: 0 };
  if (units) return `${formatNumber(amount, locale, digits)}\u00a0${units[currency] ?? currency}`;
  return createLocaleFormatters(locale).currency(amount, currency, { ...digits, currencyDisplay: 'narrowSymbol' });
}
