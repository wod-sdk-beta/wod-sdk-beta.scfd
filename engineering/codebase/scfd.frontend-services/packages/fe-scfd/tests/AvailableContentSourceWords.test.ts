import { describe, expect, it } from 'vitest';
import { CatalogKinds, catalogOffText } from '../src/admin/scfdConsole/AvailableContentSourceWords';

describe('available source words', () => {
  it('writes the kind pills in lowercase and keeps the headings’ capitals', () => {
    expect(CatalogKinds.map(({ pill }) => pill)).toEqual(['events', 'listings']);
    expect(CatalogKinds.map(({ heading }) => heading)).toEqual(['Events', 'Listings']);
  });

  it('says when an entry was turned off as a lowercase pill label', () => {
    expect(catalogOffText({ updatedAtUtc: '2026-11-18T12:00:00Z' })).toBe('turned off 18 Nov 2026');
    expect(catalogOffText({ updatedAtUtc: undefined })).toBe('turned off');
  });
});
