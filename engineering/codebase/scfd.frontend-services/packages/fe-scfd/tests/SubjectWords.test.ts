import { describe, expect, it } from 'vitest';
import { eventLines } from '../src/admin/scfdConsole/EventWords';
import { factsOf, listPriceOf, wordOf } from '../src/admin/scfdConsole/ListingWords';
import { countsText, monthHeading, occurrenceDates, roleWords } from '../src/admin/scfdConsole/SubjectWords';
import { SubjectsTexts } from '../src/admin/scfdConsole/texts/subjects/SubjectsTexts';

const plain = (text: string | undefined) => text?.replace(/\u00a0/g, ' ').replace(/\u2011/g, '-');

describe('the words of subjects, listings and events', () => {
  it('writes one subject, listing and event in every form they take', () => {
    expect({
      month: plain(occurrenceDates({ starts: '2026-10-01', precisionLevel: 'month' })),
      heading: plain(monthHeading('2026-11-01')),
      counts: plain(countsText({ occurrences: 2, posts: 5, contentSources: 1 })),
      role: roleWords({ roleType: 'update', updates: ['dates', 'place'] }),
      facts: factsOf({ rooms: 2, totalAreaM2: 51.5, floor: 4, buildingFloors: 9 }).map((fact) => plain(fact)),
      price: plain(listPriceOf({ min: 400, currency: 'USD' }, 'month')),
      kind: wordOf('apartment'),
      category: SubjectsTexts.listing.category,
      event: eventLines({
        name: 'Show',
        occurrences: [{ starts: '2026-11-21', certaintyType: 'stated' }],
        formatType: 'runway',
        accessType: 'ticketed',
        prices: [],
      } as unknown as Parameters<typeof eventLines>[0]).map((line) => plain(line.text)),
    }).toEqual({
      month: 'Oct 2026',
      heading: 'November 2026',
      counts: '2 runs · 5 posts · 1 source',
      role: 'update: dates, place',
      facts: ['2 rooms', '51.5 m²', 'Floor 4 of 9'],
      price: 'From 400 USD / month',
      kind: 'Apartment',
      category: 'real estate',
      event: ['Show', '21 Nov 2026 · stated', 'runway · ticketed'],
    });
  });
});
