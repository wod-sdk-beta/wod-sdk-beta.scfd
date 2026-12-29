import { describe, expect, it } from 'vitest';
import { formatShortCount } from '../src/to-extract/foundation/formatters/Count';
import {
  formatLatency,
  formatMeasuredDuration,
  type DurationWords,
} from '../src/to-extract/foundation/formatters/Duration';
import { formatMicroUsd } from '../src/to-extract/foundation/formatters/Money';
import { formatElapsed, formatSpan, type ElapsedWords } from '../src/to-extract/foundation/formatters/Span';
import { codeToWords, toSentence } from '../src/to-extract/foundation/formatters/Text';

const words: ElapsedWords = {
  seconds: (count) => `${count}sec`,
  minutes: (count) => `${count}mn`,
  hours: (count) => `${count}hr`,
  days: (count) => `${count}j`,
};

const symbols: DurationWords = {
  milliseconds: (count) => `${count}MS`,
  seconds: (count) => `${count}S`,
  minutes: (count) => `${count}M`,
  hours: (count) => `${count}H`,
};

describe('formatSpan', () => {
  it.each([
    [0, '0mn', '0mn'],
    [-5, '-5mn', '-5mn'],
    [59, '59mn', '59mn'],
    [60, '1hr', '1hr'],
    [61, '1hr', '1hr 1mn'],
    [1439, '23hr', '23hr 59mn'],
    [1440, '1j', '1j'],
    [2879, '1j', '1j'],
  ])('writes %i minutes as %s, or %s with the minutes past the hour', (minutes, short, long) => {
    expect(formatSpan(minutes, words, false)).toBe(short);
    expect(formatSpan(minutes, words, true)).toBe(long);
  });
});

describe('formatElapsed', () => {
  const start = '2026-11-10T08:00:00.000Z';
  const after = (milliseconds: number) => new Date(Date.parse(start) + milliseconds).toISOString();

  it.each([
    [0, '0sec'],
    [-90_000, '0sec'],
    [59_499, '59sec'],
    [59_500, '1mn'],
    [3_900_000, '1hr 5mn'],
  ])('writes %i milliseconds as %s', (milliseconds, expected) => {
    expect(formatElapsed(start, after(milliseconds), 'America/New_York', words)).toBe(expected);
  });

  it('is nothing until both ends read', () => {
    expect(formatElapsed(start, undefined, 'UTC', words)).toBeUndefined();
    expect(formatElapsed('soon', start, 'UTC', words)).toBeUndefined();
  });
});

describe('formatMeasuredDuration', () => {
  it.each([
    [-5000, '0MS'],
    [0, '0MS'],
    [999, '999MS'],
    [1000, '1.0S'],
    [59_999, '60.0S'],
    [60_000, '1M 0S'],
    [3_599_499, '59M 59S'],
    [3_599_500, '1H 0M'],
    [3_660_000, '1H 1M'],
  ])('writes %i milliseconds as %s', (milliseconds, expected) => {
    expect(formatMeasuredDuration(milliseconds, symbols)).toBe(expected);
  });

  it('keeps a long latency in seconds', () => {
    expect(formatLatency(75_000, symbols)).toBe('75.0S');
  });
});

describe('formatShortCount', () => {
  it.each([
    [0, '0'],
    [-5, '-5'],
    [999, '999'],
    [1000, '1K'],
    [1049, '1K'],
    [1400, '1.4K'],
    [9999, '10K'],
    [10_500, '11K'],
  ])('writes %i as %s', (count, expected) => {
    expect(formatShortCount(count, (value) => `${value}K`)).toBe(expected);
  });
});

describe('formatMicroUsd', () => {
  it.each([
    [0, '$0'],
    [1, '$0.0000'],
    [300, '$0.0003'],
    [10_000, '$0.010'],
    [999_000, '$0.999'],
    [1_000_000, '$1.00'],
  ])('writes %i micro-dollars as %s', (microUsd, expected) => {
    expect(formatMicroUsd(microUsd)).toBe(expected);
  });

  it('leaves the currency to the words of the caller', () => {
    expect(formatMicroUsd(0, (amount) => `${amount} USD`)).toBe('0 USD');
    expect(formatMicroUsd(300, (amount) => `${amount} USD`)).toBe('0.0003 USD');
  });
});

describe('the words of a code and of a message', () => {
  it('splits a code into lower-case words', () => {
    expect(codeToWords('pageLimit')).toBe('page limit');
    expect(codeToWords(' rate_limited-Now ')).toBe('rate limited now');
    expect(codeToWords('')).toBe('');
  });

  it('closes a message into one sentence without doubling its stop', () => {
    expect(toSentence('  it failed ')).toBe('It failed.');
    expect(toSentence('why?')).toBe('Why?');
    expect(toSentence('one…')).toBe('One…');
    expect(toSentence('   ')).toBe('');
  });
});
