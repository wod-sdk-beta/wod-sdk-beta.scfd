import { describe, expect, it } from 'vitest';
import { countNoun } from '../src/to-extract/foundation/formatters/Count';
import { formatNumber } from '../src/to-extract/foundation/formatters/NumberFormatters';

describe('counts and numbers', () => {
  it('counts a noun in the singular for one alone', () => {
    expect([1, 0, 2].map((count) => countNoun(count, 'day'))).toEqual(['1 day', '0 days', '2 days']);
    expect(countNoun(2, 'city', 'cities')).toBe('2 cities');
  });

  it('writes a number with its thousands grouped', () => {
    expect(formatNumber(12500.5)).toBe('12,500.5');
  });
});
