import { mount } from '@vue/test-utils';
import { describe, expect, it } from 'vitest';
import PostPublisherSection from '../src/admin/scfdConsole/PostPublisherSection.vue';
import PostPublisherTile from '../src/admin/scfdConsole/PostPublisherTile.vue';
import { galleryPublishersOf } from '../src/admin/scfdConsole/PostPublishers';
import { PillIcon, readMethodOf, platformInstanceTypeLabel } from '../src/admin';
import type { PostPublisherModel } from '../src/contracts';

describe('admin export', () => {
  it('carries what the console trail draws a crumb with', () => {
    expect(PillIcon).toBeDefined();
    expect(readMethodOf('other')).toBe('site');
    expect(readMethodOf('instagram')).toBe('instagram');
    expect(platformInstanceTypeLabel('other')).toBe('Website');
    expect(platformInstanceTypeLabel('instagram')).toBe('Instagram');
  });
});

describe('publisher names on the Sources page', () => {
  const declared = {
    description: 'Event listings.',
    isRegistered: true,
    createdAt: '2026-11-10T08:00:00Z',
    updatedAt: '2026-11-10T08:00:00Z',
  };
  const publishers: PostPublisherModel[] = [
    { id: 'afisha', key: 'afisha', name: 'Afisha Media Group', ...declared },
    { id: 'teplo', key: 'teplo', name: 'Teplo Home Bakery', ...declared },
  ];
  const [afisha, teplo] = galleryPublishersOf(publishers, []);

  it('gives each gallery publisher its name', () => {
    expect(afisha).toMatchObject({ name: 'Afisha Media Group' });
    expect(teplo).toMatchObject({ name: 'Teplo Home Bakery' });
  });

  it('prints the name on the tile and the section heading', () => {
    const section = mount(PostPublisherSection, {
      props: { publisher: afisha!, sources: [], view: 'cards', isExpanded: true },
    });
    expect(section.get('h3').text()).toBe('Afisha Media Group');

    const tile = mount(PostPublisherTile, { props: { publisher: teplo! } });
    expect(tile.get('h3').text()).toBe('Teplo Home Bakery');
    expect(tile.get('article').attributes('aria-label')).toBe('Teplo Home Bakery');
  });
});
