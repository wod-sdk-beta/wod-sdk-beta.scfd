import { flushPromises, mount } from '@vue/test-utils';
import { describe, expect, it, vi } from 'vitest';
import { InertPillVariant } from '@wow-two-beta/fe/presentation/display';
import ListingCardFacts from '../src/admin/scfdConsole/ListingCardFacts.vue';
import ListingPostFacts from '../src/admin/scfdConsole/ListingPostFacts.vue';
import PhotoGallery from '../src/admin/scfdConsole/PhotoGallery.vue';

describe('apartment listing views', () => {
  it('keeps the Posts card to its price, adds the place and the parsed facts on a processed card, and holds them all on the page', () => {
    const listing = {
      rooms: 2,
      floor: 4,
      buildingFloors: 9,
      totalAreaM2: 58,
      district: 'Chilonzor tumani',
      city: 'Toshkent shahri',
      transactionType: 'rent',
      price: { amount: 400, currency: 'USD' },
    };
    const card = mount(ListingCardFacts, { props: { variant: 'frost', listing, onImage: true } });
    const pills = card.findAll(`[data-variant="${InertPillVariant.Frost}"]`);
    expect(pills.map((pill) => pill.attributes('title'))).toEqual(['400 USD']);
    for (const pill of pills) expect(pill.attributes('data-variant')).toBe(InertPillVariant.Frost);
    expect(card.text()).not.toMatch(/rooms|m²|Floor/);
    expect(card.find('[aria-label="Property facts"]').exists()).toBe(false);
    expect(card.find('[data-listing-place]').exists()).toBe(false);
    expect(card.find('[data-listing-offer]').exists()).toBe(false);
    // The grid card's category rests on its photo, not on the panel.
    expect(card.find('[data-listing-category]').exists()).toBe(false);
    const processed = mount(ListingCardFacts, { props: { variant: 'frost', listing, onImage: true, processed: true } });
    expect(processed.findAll('[data-listing-place]').map((pill) => pill.attributes('title'))).toEqual([
      'Chilonzor tumani',
      'Toshkent shahri',
    ]);
    expect(
      processed
        .get('[aria-label="Property facts"]')
        .findAll('li')
        .map((fact) => fact.text()),
    ).toEqual(['2 rooms', '58 m²', 'Floor 4 of 9']);
    const detail = mount(ListingPostFacts, {
      props: {
        listing: {
          schema: 'wow2.listing.v1',
          property: { type: 'apartment' },
          unit: { rooms: 2, floor: 4, buildingFloors: 9 },
          unknownValues: [
            { path: '/property/renovationType', sourcePath: '/fields/detail/repair', raw: '4', reason: 'providerCode' },
          ],
        },
        description: 'Two rooms near the metro.',
      },
    });
    expect(detail.get('section[aria-label="Property"]').text()).toContain('Floor 4 of 9');
    expect(detail.get('section[aria-label="Description"]').text()).toContain('Two rooms');
    expect(detail.get('details').text()).toContain('Repair');
    expect(detail.find('details[open]').exists()).toBe(false);
  });

  it('links the place to both maps on a processed card only, and shows none without a place', () => {
    const listing = { rooms: 2, city: 'Tashkent', district: 'Chilonzor' };
    expect(
      mount(ListingCardFacts, { props: { variant: 'outline', listing } })
        .find('[data-map-provider]')
        .exists(),
    ).toBe(false);
    const processed = mount(ListingCardFacts, { props: { variant: 'outline', listing, processed: true } });
    const links = processed.findAll('a[data-map-provider]');
    expect(links).toHaveLength(2);
    for (const link of links) expect(link.attributes('href')).toContain(encodeURIComponent('Chilonzor · Tashkent'));
    expect(
      mount(ListingCardFacts, { props: { variant: 'outline', listing: { rooms: 2 }, processed: true } })
        .find('[data-map-provider]')
        .exists(),
    ).toBe(false);
  });

  it('puts the currency glyph in the pill’s leading slot before the exact amount, and says Negotiable with no glyph for a price with no number', () => {
    const priceOf = (price: { amount?: number; currency?: string; raw?: string }, period?: string) =>
      mount(ListingCardFacts, { props: { variant: 'outline', listing: { price, periodType: period } } }).get(
        '[data-listing-price]',
      );
    for (const [currency, glyph] of [
      ['USD', 'dollar-sign'],
      ['UYE', 'dollar-sign'],
      ['EUR', 'euro'],
      ['RUB', 'russian-ruble'],
    ] as const) {
      const pill = priceOf({ amount: 12500, currency }, 'month');
      const icon = pill.get('[data-pill-leading] > svg[data-currency]');
      expect(icon.classes()).toContain(`lucide-${glyph}-icon`);
      expect(icon.attributes('aria-label')).toBeUndefined();
      expect(icon.attributes('aria-hidden')).toBe('true');
      expect(pill.get('[data-pill-row] .sr-only').text()).toBeTruthy();
      expect(pill.find('[data-pill-label] svg').exists()).toBe(false);
      const parts = [...pill.get('[data-pill-row]').element.children].filter(
        (part) => !part.classList.contains('sr-only'),
      );
      expect(parts.map((part) => part.textContent)).toEqual(['12,500', '/ month']);
    }
    const som = priceOf({ amount: 3300000, currency: 'UZS' });
    expect(som.get('svg[data-currency="UZS"]').attributes('data-som-glyph')).toBe('');
    const currencyName = som.get('[data-pill-row] .sr-only').text();
    expect(currencyName).toBeTruthy();
    expect(som.get('svg[data-currency="UZS"]').attributes('aria-label')).toBeUndefined();
    expect(som.text()).toBe(`${currencyName}3,300,000`);
    expect(som.attributes('title')).toBe('3,300,000 UZS');
    const priceRow = som.get('[data-pill-row]');
    expect(priceRow.classes()).toEqual(expect.arrayContaining(['flex', 'items-center', 'min-w-0']));
    expect(som.find('[data-pill-leading] > svg[data-currency]').exists()).toBe(true);
    expect(priceRow.find('[data-currency]').exists()).toBe(false);
    expect(priceRow.get('.tabular-nums').classes()).toContain('truncate');
    const negotiable = priceOf({ raw: 'Договорная' }, 'month');
    expect(negotiable.text()).toBe('Negotiable');
    expect(negotiable.attributes('data-listing-price')).toBe('negotiable');
    expect(negotiable.find('svg').exists()).toBe(false);
    expect(
      mount(ListingCardFacts, { props: { variant: 'outline', listing: { rooms: 2 } } })
        .find('[data-listing-price]')
        .exists(),
    ).toBe(false);
  });

  it('labels a Posts row with its general category beside the price, without the place or the offer', () => {
    const listing = {
      district: 'Chilonzor tumani',
      city: 'Toshkent shahri',
      transactionType: 'sale',
      price: { amount: 400, currency: 'USD' },
    };
    const row = mount(ListingCardFacts, { props: { variant: 'outline', listing } });
    expect(row.find('[data-listing-place]').exists()).toBe(false);
    expect(row.find('[data-listing-offer]').exists()).toBe(false);
    const category = row.get('[data-listing-category]');
    expect(category.text()).toBe('real estate');
    expect(category.attributes('data-variant')).toBe(InertPillVariant.Outline);
    expect(category.get('svg').classes()).toContain('lucide-house-icon');
    expect(category.element.previousElementSibling).toBe(row.get('[data-listing-price]').element);
    expect(
      mount(ListingCardFacts, { props: { variant: 'outline', listing: {} } })
        .get('[data-listing-category]')
        .text(),
    ).toBe('real estate');
    const processed = mount(ListingCardFacts, { props: { variant: 'outline', listing, processed: true } });
    expect(processed.find('[data-listing-category]').exists()).toBe(false);
    expect(processed.get('[data-listing-offer]').text()).toBe('for sale');
    expect(processed.findAll('[data-listing-place]')).toHaveLength(2);
  });

  it('shows the district and the city as two pills that truncate apart, each with its full name', () => {
    const card = mount(ListingCardFacts, {
      props: {
        variant: 'frost',
        listing: { district: 'Мирзо-Улугбекский район', city: 'Ташкент' },
        onImage: true,
        processed: true,
      },
    });
    const [district, city] = card.findAll('[data-listing-place]');
    expect(district!.attributes('data-listing-place')).toBe('district');
    expect(district!.attributes('title')).toBe('Мирзо-Улугбекский район');
    expect(district!.get('[data-pill-label]').text()).toBe('Мирзо-Улугбекский');
    expect(district!.find('[data-pill-leading] svg').exists()).toBe(true);
    expect(district!.find('[data-pill-label] svg').exists()).toBe(false);
    expect(city!.attributes('title')).toBe('Ташкент');
    expect(city!.get('[data-pill-label]').text()).toBe('Ташкент');
    expect(city!.find('svg').exists()).toBe(false);
    expect(district!.get('[data-pill-label]').classes()).toEqual(expect.arrayContaining(['min-w-0', 'truncate']));
    for (const pill of [district!, city!]) expect(pill.element.parentElement!.classList.contains('min-w-0')).toBe(true);
    // The pill is a flex item of its <li>, so the row is exactly the pill's height.
    for (const pill of [district!, city!]) expect(pill.element.parentElement!.classList.contains('flex')).toBe(true);
    const withFacts = mount(ListingCardFacts, {
      props: { variant: 'frost', listing: { rooms: 2, city: 'Ташкент' }, processed: true },
    });
    const factItems = withFacts.findAll('[aria-label="Property facts"] > li');
    expect(factItems.length).toBeGreaterThan(0);
    for (const item of factItems) expect(item.classes()).toContain('flex');
    const cityOnly = mount(ListingCardFacts, {
      props: { variant: 'outline', listing: { city: 'Ташкент' }, processed: true },
    });
    expect(cityOnly.findAll('[data-listing-place]').map((pill) => pill.attributes('data-listing-place'))).toEqual([
      'city',
    ]);
  });
});

describe('captured post photos', () => {
  it('sizes the lead column from portrait, square and landscape images', async () => {
    const gallery = mount(PhotoGallery, { props: { images: ['/lead.jpg', '/second.jpg', '/third.jpg'] } });
    try {
      const lead = gallery.get('button[aria-label="Open photo 1"] img');
      const mosaic = gallery.get<HTMLElement>('[style*="--mosaic-columns"]');
      for (const [width, height, aspect] of [
        [800, 1000, 0.8],
        [800, 800, 1],
        [1200, 800, 1.5],
      ]) {
        Object.defineProperties(lead.element, {
          naturalWidth: { value: width, configurable: true },
          naturalHeight: { value: height, configurable: true },
        });
        await lead.trigger('load');
        expect(mosaic.element.style.getPropertyValue('--mosaic-columns')).toBe(
          `minmax(0, ${aspect}fr) minmax(0, 0.4fr)`,
        );
      }
    } finally {
      gallery.unmount();
    }
  });

  it('shows whole previews and opens the overflow tile at its photo', async () => {
    const images = Array.from({ length: 6 }, (_, index) => `/test/photos/${index + 1}.png`);
    const gallery = mount(PhotoGallery, { props: { images }, attachTo: document.body });
    try {
      expect(gallery.findAll('button')).toHaveLength(5);
      expect(gallery.findAll('img').every((image) => image.classes().includes('object-contain'))).toBe(true);
      const last = gallery.get('button[aria-label="View all 6 photos"]');
      expect(last.text()).toBe('+1');
      await last.trigger('click');
      const dialog = () => document.body.querySelector('[role="dialog"]');
      await vi.waitFor(() => expect(dialog()?.querySelector('img')?.getAttribute('src')).toBe(images[4]));
      dialog()!.querySelector<HTMLButtonElement>('button[aria-label="Next image"]')!.click();
      await flushPromises();
      expect(dialog()?.querySelector('img')?.getAttribute('src')).toBe(images[5]);
    } finally {
      gallery.unmount();
    }
  });
});
