import { flushPromises, mount } from '@vue/test-utils';
import { describe, expect, it, vi } from 'vitest';
import ListingCardFacts from '../src/admin/harvestConsole/ListingCardFacts.vue';
import ListingGallery from '../src/admin/harvestConsole/ListingGallery.vue';
import ListingPostFacts from '../src/admin/harvestConsole/ListingPostFacts.vue';
import PhotoGallery from '../src/admin/harvestConsole/PhotoGallery.vue';

describe('apartment listing views', () => {
  it('keeps the Posts card to its price, adds the place and the parsed facts on a processed card, and holds them all on the page', () => {
    const listing = {
      rooms: 2,
      floor: 4,
      buildingFloors: 9,
      totalAreaM2: 58,
      district: 'Chilonzor tumani',
      city: 'Toshkent shahri',
      transaction: 'rent',
      price: { amount: 400, currency: 'USD' },
    };
    const card = mount(ListingCardFacts, { props: { listing, onImage: true } });
    const pills = card.findAll('[data-tone="frost"]');
    expect(pills.map((pill) => pill.attributes('title'))).toEqual(['400 USD']);
    expect(pills.every((pill) => pill.classes().includes('min-h-7'))).toBe(true);
    expect(card.text()).not.toMatch(/rooms|m²|Floor/);
    expect(card.find('[aria-label="Property facts"]').exists()).toBe(false);
    expect(card.find('[data-listing-place]').exists()).toBe(false);
    expect(card.find('[data-listing-offer]').exists()).toBe(false);
    // The grid card's category rests on its photo, not on the panel.
    expect(card.find('[data-listing-category]').exists()).toBe(false);
    const processed = mount(ListingCardFacts, { props: { listing, onImage: true, processed: true } });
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
          property: { kind: 'apartment' },
          unit: { rooms: 2, floor: 4, buildingFloors: 9 },
          unknownValues: [
            { path: '/property/renovation', sourcePath: '/fields/detail/repair', raw: '4', reason: 'providerCode' },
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
    expect(mount(ListingCardFacts, { props: { listing } }).find('[data-map-provider]').exists()).toBe(false);
    const processed = mount(ListingCardFacts, { props: { listing, processed: true } });
    const links = processed.findAll('a[data-map-provider]');
    expect(links).toHaveLength(2);
    for (const link of links) expect(link.attributes('href')).toContain(encodeURIComponent('Chilonzor · Tashkent'));
    expect(
      mount(ListingCardFacts, { props: { listing: { rooms: 2 }, processed: true } })
        .find('[data-map-provider]')
        .exists(),
    ).toBe(false);
  });

  it('puts the currency glyph left of the exact amount, and says Negotiable with no glyph for a price with no number', () => {
    const priceOf = (price: { amount?: number; currency?: string; raw?: string }, period?: string) =>
      mount(ListingCardFacts, { props: { listing: { price, period } } }).get('[data-listing-price]');
    for (const [currency, glyph] of [
      ['USD', 'dollar-sign'],
      ['UYE', 'dollar-sign'],
      ['EUR', 'euro'],
      ['RUB', 'russian-ruble'],
    ] as const) {
      const pill = priceOf({ amount: 12500, currency }, 'month');
      const icon = pill.get('svg[data-currency]');
      expect(icon.classes()).toContain(`lucide-${glyph}-icon`);
      expect(icon.attributes('role')).toBe('img');
      expect(icon.attributes('aria-label')).toBeTruthy();
      const parts = [...icon.element.parentElement!.children];
      expect(parts[0]).toBe(icon.element);
      expect(parts.slice(1).map((part) => part.textContent)).toEqual(['12,500', '/ month']);
    }
    const som = priceOf({ amount: 3300000, currency: 'UZS' });
    expect(som.get('svg[data-currency="UZS"]').attributes('data-som-glyph')).toBe('');
    expect(som.get('svg[data-currency="UZS"]').attributes('aria-label')).toBeTruthy();
    expect(som.text()).toBe('3,300,000');
    expect(som.attributes('title')).toBe('3,300,000 UZS');
    const priceRow = som.get('[data-pill-row]');
    expect(priceRow.classes()).toEqual(expect.arrayContaining(['flex', 'items-center', 'min-w-0']));
    expect(priceRow.element.children[0]).toBe(som.get('svg[data-currency]').element);
    expect(priceRow.element.children[1]!.classList.contains('truncate')).toBe(true);
    const negotiable = priceOf({ raw: 'Договорная' }, 'month');
    expect(negotiable.text()).toBe('Negotiable');
    expect(negotiable.attributes('data-listing-price')).toBe('negotiable');
    expect(negotiable.find('svg').exists()).toBe(false);
    expect(
      mount(ListingCardFacts, { props: { listing: { rooms: 2 } } })
        .find('[data-listing-price]')
        .exists(),
    ).toBe(false);
  });

  it('labels a Posts row with its general category beside the price, without the place or the offer', () => {
    const listing = {
      district: 'Chilonzor tumani',
      city: 'Toshkent shahri',
      transaction: 'sale',
      price: { amount: 400, currency: 'USD' },
    };
    const row = mount(ListingCardFacts, { props: { listing } });
    expect(row.find('[data-listing-place]').exists()).toBe(false);
    expect(row.find('[data-listing-offer]').exists()).toBe(false);
    const category = row.get('[data-listing-category]');
    expect(category.text()).toBe('Real estate');
    expect(category.attributes('data-tone')).toBe('outline');
    expect(category.get('svg').classes()).toContain('lucide-house-icon');
    expect(category.element.previousElementSibling).toBe(row.get('[data-listing-price]').element);
    expect(
      mount(ListingCardFacts, { props: { listing: {} } })
        .get('[data-listing-category]')
        .text(),
    ).toBe('Real estate');
    const processed = mount(ListingCardFacts, { props: { listing, processed: true } });
    expect(processed.find('[data-listing-category]').exists()).toBe(false);
    expect(processed.get('[data-listing-offer]').text()).toBe('For sale');
    expect(processed.findAll('[data-listing-place]')).toHaveLength(2);
  });

  it('shows the district and the city as two pills that truncate apart, each with its full name', () => {
    const card = mount(ListingCardFacts, {
      props: { listing: { district: 'Мирзо-Улугбекский район', city: 'Ташкент' }, onImage: true, processed: true },
    });
    const [district, city] = card.findAll('[data-listing-place]');
    expect(district!.attributes('data-listing-place')).toBe('district');
    expect(district!.attributes('title')).toBe('Мирзо-Улугбекский район');
    expect(district!.get('span.truncate').text()).toBe('Мирзо-Улугбекский');
    expect(district!.find('svg').exists()).toBe(true);
    expect(city!.attributes('title')).toBe('Ташкент');
    expect(city!.get('span.truncate').text()).toBe('Ташкент');
    expect(city!.find('svg').exists()).toBe(false);
    const row = district!.get('[data-pill-row]');
    expect(row.classes()).toEqual(expect.arrayContaining(['flex', 'items-center', 'min-w-0']));
    expect(row.classes()).not.toContain('flex-wrap');
    expect(row.element.children[0]!.tagName.toLowerCase()).toBe('svg');
    expect(row.get('span.truncate').text()).toBe('Мирзо-Улугбекский');
    for (const pill of [district!, city!]) expect(pill.element.parentElement!.classList.contains('min-w-0')).toBe(true);
    const cityOnly = mount(ListingCardFacts, { props: { listing: { city: 'Ташкент' }, processed: true } });
    expect(cityOnly.findAll('[data-listing-place]').map((pill) => pill.attributes('data-listing-place'))).toEqual([
      'city',
    ]);
  });

  it('keeps the chosen photo when a different thumbnail fails', async () => {
    const images = ['/test/photos/first.png', '/test/photos/second.png', '/test/photos/third.png'];
    const gallery = mount(ListingGallery, { props: { images, removed: false } });
    const main = () => gallery.get('img[alt^="Property photo"]');
    await gallery.get('button[aria-label="Show property photo 2"]').trigger('click');
    expect(main().attributes('src')).toBe(images[1]);
    await gallery.get('button[aria-label="Show property photo 1"] img').trigger('error');
    expect(main().attributes('src')).toBe(images[1]);
    expect(gallery.findAll('button')).toHaveLength(2);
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
