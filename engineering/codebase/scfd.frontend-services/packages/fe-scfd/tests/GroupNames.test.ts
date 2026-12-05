import { mount } from '@vue/test-utils';
import { describe, expect, it } from 'vitest';
import SourceGroupSection from '../src/admin/scfdConsole/SourceGroupSection.vue';
import SourceGroupTile from '../src/admin/scfdConsole/SourceGroupTile.vue';
import { galleryGroupsOf } from '../src/admin/scfdConsole/SourceGroups';
import { PillIcon, readMethodOf, sourceTypeLabel } from '../src/admin';
import type { SourceGroupModel } from '../src/contracts';

describe('admin export', () => {
  it('carries what the console trail draws a crumb with', () => {
    expect(PillIcon).toBeDefined();
    expect(readMethodOf('feed')).toBe(readMethodOf('site'));
    expect(readMethodOf('instagram')).toBe('instagram');
    expect(sourceTypeLabel('feed')).toBe('Website');
    expect(sourceTypeLabel('instagram')).toBe('Instagram');
  });
});

describe('group names on the Sources page', () => {
  const groups: SourceGroupModel[] = [
    { id: 'afisha', name: 'Afisha Media Group' },
    { id: 'teplo', name: 'Teplo Home Bakery' },
  ];
  const [afisha, teplo] = galleryGroupsOf(groups, []);

  it('gives each gallery group its name', () => {
    expect(afisha).toMatchObject({ name: 'Afisha Media Group' });
    expect(teplo).toMatchObject({ name: 'Teplo Home Bakery' });
  });

  it('prints the name on the tile and the section heading', () => {
    const section = mount(SourceGroupSection, {
      props: { group: afisha!, sources: [], view: 'cards', isExpanded: true },
    });
    expect(section.get('h3').text()).toBe('Afisha Media Group');

    const tile = mount(SourceGroupTile, { props: { group: teplo! } });
    expect(tile.get('h3').text()).toBe('Teplo Home Bakery');
    expect(tile.get('article').attributes('aria-label')).toBe('Teplo Home Bakery');
  });
});
