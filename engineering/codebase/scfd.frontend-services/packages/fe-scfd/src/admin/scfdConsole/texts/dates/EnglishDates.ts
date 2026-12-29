/** Contains the English words of times, dates, ages and spans. */
export const EnglishDates = {
  today: 'today',
  yesterday: 'yesterday',
  justNow: 'just now',
  /** A span's units, with their counts. */
  span: {
    seconds: (count: number) => `${count} s`,
    minutes: (count: number) => `${count} min`,
    hours: (count: number) => `${count} h`,
    days: (count: number) => `${count} d`,
  },
  /** A span's units where the room is short: a pill, a countdown. */
  short: {
    minutes: (count: number) => `${count} min`,
    hours: (count: number) => `${count} h`,
  },
  /** An age's units that are written in full. */
  age: {
    hours: (count: number) => (count === 1 ? `${count} hour` : `${count} hours`),
    days: (count: number) => (count === 1 ? `${count} day` : `${count} days`),
    months: (count: number) => (count === 1 ? `${count} month` : `${count} months`),
    years: (count: number) => (count === 1 ? `${count} year` : `${count} years`),
  },
  /** A measured length: a run's, or a model call's latency; seconds may come as text, `1.8`. */
  measured: {
    milliseconds: (count: number) => `${count}ms`,
    seconds: (count: number | string) => `${count}s`,
    minutes: (count: number) => `${count}m`,
    hours: (count: number) => `${count}h`,
  },
  ago: (age: string) => `${age} ago`,
  took: (span: string) => `took ${span}`,
  dueIn: (span: string) => `in ${span}`,
  /** How long a pause still lasts. */
  lasts: (span: string) => `for ${span}`,
};

/** The shape every language of these texts has. */
export type DatesTexts = typeof EnglishDates;
