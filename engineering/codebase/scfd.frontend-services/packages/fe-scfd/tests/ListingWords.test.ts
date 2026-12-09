import { describe, expect, it } from 'vitest';
import {
  cardPriceOf,
  currencyNameOf,
  districtNameOf,
  factsOf,
  floorOf,
  listPriceOf,
  listingOf,
  placePillsOf,
} from '../src/admin/scfdConsole/ListingWords';

describe('housing listing display', () => {
  it('keeps unit floor and total floors separate, including ground level', () => {
    expect(factsOf({ rooms: 2, totalAreaM2: 51, floor: 0, buildingFloors: 9 })).toEqual([
      '2 rooms',
      '51 m²',
      'Floor 0 of 9',
    ]);
    expect(floorOf(undefined, 9)).toBe('9 building floors');
    expect(factsOf({ floor: 5, buildingFloors: 2 })).toEqual(['Check floor']);
    expect(factsOf({})).toEqual([]);
  });

  it('shows a published currency or preserves the original unresolved label', () => {
    expect(listPriceOf({ amount: 600, currency: 'USD' }, 'month')).toBe('600 USD / month');
    expect(listPriceOf({ amount: 600, raw: '600 у.е.' })).toBe('600 у.е.');
    expect(listPriceOf({ amount: 0, currency: 'UZS' })).toBe('0 UZS');
  });

  it('shows the advertised use and level together with the price basis', () => {
    expect(factsOf({ space: { level: 'semi-basement', useType: 'residential' }, rooms: 3, floor: 0 })).toEqual([
      'Residential',
      '3 rooms',
      'Semi-basement',
    ]);
    expect(factsOf({ space: { level: 'basement', useType: 'commercial', commercialType: 'office' } })).toEqual([
      'Office',
      'Basement',
    ]);
    expect(listPriceOf({ amount: 10, currency: 'USD', basis: 'per-square-meter' }, 'month')).toBe(
      '10 USD / m² / month',
    );
  });

  it('states a card price exactly per currency: grouped thousands, every decimal, the basis and the period', () => {
    expect(cardPriceOf({ amount: 1200, currency: 'USD' }, 'month')).toEqual({
      kind: 'amount',
      currency: 'USD',
      amount: '1,200',
      per: 'month',
      title: '1,200 USD / month',
    });
    expect(cardPriceOf({ amount: 1200, currency: 'UYE', raw: '1 200 у.е.' }, 'month')).toMatchObject({
      currency: 'USD',
      amount: '1,200',
      title: '1,200 USD / month',
    });
    expect(cardPriceOf({ amount: 3300000, currency: 'UZS' })).toEqual({
      kind: 'amount',
      currency: 'UZS',
      amount: '3,300,000',
      per: undefined,
      title: '3,300,000 UZS',
    });
    expect(cardPriceOf({ amount: 2348.72, currency: 'eur' })).toMatchObject({ currency: 'EUR', amount: '2,348.72' });
    expect(cardPriceOf({ amount: 1234567.891, currency: 'RUB' }, 'day')).toMatchObject({
      amount: '1,234,567.891',
      per: 'day',
    });
    expect(cardPriceOf({ amount: 10, currency: 'USD', basis: 'per-square-meter' }, 'month')).toMatchObject({
      per: 'm² / month',
      title: '10 USD / m² / month',
    });
    expect(cardPriceOf({ amount: 0, currency: 'UZS' })).toMatchObject({ amount: '0', currency: 'UZS' });
    expect(currencyNameOf('UYE')).toBe(currencyNameOf('USD'));
  });

  it('says Negotiable for a price with no number and leaves inexact or missing prices off the card', () => {
    expect(cardPriceOf({ raw: 'Договорная' })).toEqual({ kind: 'negotiable', title: 'Negotiable' });
    expect(cardPriceOf({ currency: 'UZS' }, 'month')).toEqual({ kind: 'negotiable', title: 'Negotiable' });
    expect(cardPriceOf(undefined, 'month')).toBeUndefined();
    expect(cardPriceOf({ min: 400, max: 600, currency: 'USD' })).toBeUndefined();
    expect(cardPriceOf({ min: 400, currency: 'USD' })).toBeUndefined();
    expect(cardPriceOf({ amount: 600, raw: '600 у.е.' })).toBeUndefined();
  });

  it('splits the place into a district pill without its suffix and a city pill, each only when stated', () => {
    expect(districtNameOf('Мирабадский район')).toBe('Мирабадский');
    expect(districtNameOf("Mirzo Ulug'bek tumani")).toBe("Mirzo Ulug'bek");
    expect(districtNameOf('Yangi toshkent')).toBe('Yangi toshkent');
    expect(districtNameOf('  ')).toBeUndefined();
    expect(placePillsOf({ district: 'Чиланзарский район', city: 'Ташкент' })).toEqual([
      { key: 'district', text: 'Чиланзарский', title: 'Чиланзарский район' },
      { key: 'city', text: 'Ташкент', title: 'Ташкент' },
    ]);
    expect(placePillsOf({ city: 'Toshkent shahri' })).toEqual([
      { key: 'city', text: 'Toshkent shahri', title: 'Toshkent shahri' },
    ]);
    expect(placePillsOf({ district: 'Chilonzor tumani' })).toEqual([
      { key: 'district', text: 'Chilonzor', title: 'Chilonzor tumani' },
    ]);
    expect(placePillsOf({ district: 'Tashkent', city: 'Tashkent' }).map((pill) => pill.key)).toEqual(['district']);
    expect(placePillsOf({})).toEqual([]);
  });

  it('accepts only the housing projection when reading older post extras', () => {
    expect(listingOf({ schema: 'olx.ad.v1', property: {}, unit: {} })).toBeUndefined();
    expect(listingOf({ schema: 'wow2.listing.v1', property: {}, unit: { floor: 2 } })?.unit.floor).toBe(2);
  });
});
