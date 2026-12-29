import type { DatesTexts } from './EnglishDates';

/** Contains the Uzbek words of times, dates, ages and spans; a unit stands in full, since a suffix follows it. */
export const UzbekDates: DatesTexts = {
  today: 'bugun',
  yesterday: 'kecha',
  justNow: 'hozirgina',
  span: {
    seconds: (count) => `${count}\u00a0soniya`,
    minutes: (count) => `${count}\u00a0daqiqa`,
    hours: (count) => `${count}\u00a0soat`,
    days: (count) => `${count}\u00a0kun`,
  },
  short: {
    minutes: (count) => `${count}\u00a0daq`,
    hours: (count) => `${count}\u00a0soat`,
  },
  age: {
    hours: (count) => `${count}\u00a0soat`,
    days: (count) => `${count}\u00a0kun`,
    months: (count) => `${count}\u00a0oy`,
    years: (count) => `${count}\u00a0yil`,
  },
  measured: {
    milliseconds: (count) => `${count}\u00a0ms`,
    seconds: (count) => `${String(count).replace('.', ',')}\u00a0s`,
    minutes: (count) => `${count}\u00a0daq`,
    hours: (count) => `${count}\u00a0soat`,
  },
  ago: (age) => `${age} oldin`,
  took: (span) => `${span} davom etdi`,
  dueIn: (span) => `${span}dan keyin`,
  lasts: (span) => `yana ${span}`,
};
