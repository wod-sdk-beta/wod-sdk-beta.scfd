import { countRussian } from '../../../../to-extract/foundation/i18n/PluralForms';
import type { DatesTexts } from './EnglishDates';

/** Contains the Russian words of times, dates, ages and spans. */
export const RussianDates: DatesTexts = {
  today: 'сегодня',
  yesterday: 'вчера',
  justNow: 'только что',
  span: {
    seconds: (count) => `${count}\u00a0с`,
    minutes: (count) => `${count}\u00a0мин`,
    hours: (count) => `${count}\u00a0ч`,
    days: (count) => `${count}\u00a0дн.`,
  },
  short: {
    minutes: (count) => `${count}\u00a0мин`,
    hours: (count) => `${count}\u00a0ч`,
  },
  age: {
    hours: (count) => countRussian(count, 'час', 'часа', 'часов'),
    days: (count) => countRussian(count, 'день', 'дня', 'дней'),
    months: (count) => countRussian(count, 'месяц', 'месяца', 'месяцев'),
    years: (count) => countRussian(count, 'год', 'года', 'лет'),
  },
  measured: {
    milliseconds: (count) => `${count}\u00a0мс`,
    seconds: (count) => `${String(count).replace('.', ',')}\u00a0с`,
    minutes: (count) => `${count}\u00a0мин`,
    hours: (count) => `${count}\u00a0ч`,
  },
  ago: (age) => `${age} назад`,
  took: (span) => `длился ${span}`,
  dueIn: (span) => `через ${span}`,
  lasts: (span) => `ещё ${span}`,
};
