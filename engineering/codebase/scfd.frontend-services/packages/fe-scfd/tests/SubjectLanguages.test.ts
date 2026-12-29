import { flushPromises, mount } from '@vue/test-utils';
import { afterEach, describe, expect, it } from 'vitest';
import { ConsoleLanguage, consoleTexts, showConsoleLanguage } from '../src/admin/scfdConsole/ConsoleLanguage';
import { eventLines } from '../src/admin/scfdConsole/EventWords';
import ListingPostFacts from '../src/admin/scfdConsole/ListingPostFacts.vue';
import { factsOf, listPriceOf, wordOf } from '../src/admin/scfdConsole/ListingWords';
import { countsText, monthHeading, occurrenceDates, roleWords } from '../src/admin/scfdConsole/SubjectWords';

afterEach(() => showConsoleLanguage(ConsoleLanguage.English));

const plain = (text: string | undefined) => text?.replace(/\u00a0/g, ' ').replace(/\u2011/g, '-');

/** One subject, listing and event in every form these words take. */
function written() {
  return {
    month: plain(occurrenceDates({ starts: '2026-10-01', precisionLevel: 'month' })),
    heading: plain(monthHeading('2026-11-01')),
    counts: plain(countsText({ occurrences: 2, posts: 5, contentSources: 1 })),
    role: roleWords({ roleType: 'update', updates: ['dates', 'place'] }),
    facts: factsOf({ rooms: 2, totalAreaM2: 51.5, floor: 4, buildingFloors: 9 }).map((fact) => plain(fact)),
    price: plain(listPriceOf({ min: 400, currency: 'USD' }, 'month')),
    kind: wordOf('apartment'),
    category: consoleTexts().subjects.listing.category,
    event: eventLines({
      name: 'Show',
      occurrences: [{ starts: '2026-11-21', certaintyType: 'stated' }],
      formatType: 'runway',
      accessType: 'ticketed',
      prices: [],
    } as unknown as Parameters<typeof eventLines>[0]).map((line) => plain(line.text)),
  };
}

describe('subjects, listings and events by language', () => {
  it('writes them in Russian with its plural forms and cases', async () => {
    await showConsoleLanguage(ConsoleLanguage.Russian);
    expect(written()).toMatchObject({
      month: 'октябрь 2026',
      heading: 'Ноябрь 2026',
      counts: '2 проведения · 5 публикаций · 1 источник',
      role: 'обновление: даты, место',
      facts: ['2 комнаты', '51,5 м²', 'Этаж 4 из 9'],
      price: 'От 400 USD / месяц',
      kind: 'Квартира',
      category: 'недвижимость',
    });
    expect(written().event).toContain('показ мод · по билетам');
  });

  it('writes them in Uzbek with the year before the month', async () => {
    await showConsoleLanguage(ConsoleLanguage.Uzbek);
    expect(written()).toMatchObject({
      month: '2026-yil oktabr',
      heading: '2026-yil noyabr',
      counts: '2 marta · 5 ta post · 1 ta manba',
      role: 'yangilanish: sanalar, joy',
      facts: ['2 xonali', '51,5 m²', '4/9-qavat'],
      price: '400 USDdan / oy',
      kind: 'Kvartira',
      category: "ko'chmas mulk",
    });
  });

  it('keeps a listing fact’s elements through a change of language, since codes key them', async () => {
    const listing = {
      schema: 'wod.listing.v1',
      property: { type: 'apartment' },
      unit: { rooms: 2 },
      features: [{ code: 'balcony', scopeType: 'unit', isPresent: true }],
      qualityFlags: ['priceRangeReversed'],
    } as const;
    const wrapper = mount(ListingPostFacts, { props: { listing } });
    const elements = () => wrapper.findAll('section, dl > div, li').map((found) => found.element);
    const before = elements();
    await showConsoleLanguage(ConsoleLanguage.Russian);
    await flushPromises();
    const after = elements();
    expect(after).toHaveLength(before.length);
    after.forEach((element, index) => expect(element).toBe(before[index]));
    expect(wrapper.get('section[aria-label="Недвижимость"]').text()).toContain('Квартира');
    expect(wrapper.get('[data-listing-features]').attributes('aria-label')).toBe('Удобства: в квартире');
    expect(wrapper.get('details').text()).toContain('Диапазон цен указан наоборот.');
    wrapper.unmount();
  });
});
