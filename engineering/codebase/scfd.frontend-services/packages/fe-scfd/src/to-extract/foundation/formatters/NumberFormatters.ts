import { createLocaleFormatters } from '@wod-sdk-beta/fe/foundation/i18n';
import { FormatLocale } from './FormatLocale';

/** A number with its thousands grouped: `12,500.5`. */
export function formatNumber(value: number, options?: Intl.NumberFormatOptions) {
  return createLocaleFormatters(FormatLocale).number(value, options);
}
