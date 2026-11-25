import { mount } from '@vue/test-utils';
import { describe, expect, it } from 'vitest';
import { groupLabel } from '../src/admin/harvestConsole/GroupLabel';
import SourceGroupSection from '../src/admin/harvestConsole/SourceGroupSection.vue';
import SourceGroupTile from '../src/admin/harvestConsole/SourceGroupTile.vue';
import { galleryGroupsOf } from '../src/admin/harvestConsole/SourceGroups';
import { groupLabel as exported, PillIcon, readMethodOf, sourceTypeLabel } from '../src/admin';
import type { SourceGroupModel } from '../src/contracts';

describe('group label', () => {
  it('prefers the short name and trims it', () => {
    expect(groupLabel({ name: 'Uzbekistan Exhibition Centre', shortName: '  Uzexpo ' })).toBe('Uzexpo');
  });

  it('falls back to the name when the short name is missing, null or blank', () => {
    expect(groupLabel({ name: 'Teplo' })).toBe('Teplo');
    expect(groupLabel({ name: 'Teplo', shortName: null })).toBe('Teplo');
    expect(groupLabel({ name: 'Teplo', shortName: '   ' })).toBe('Teplo');
  });
});

describe('admin export', () => {
  it('carries what the console trail draws a crumb with', () => {
    expect(exported).toBe(groupLabel);
    expect(PillIcon).toBeDefined();
    expect(readMethodOf('feed')).toBe(readMethodOf('site'));
    expect(readMethodOf('instagram')).toBe('instagram');
    expect(sourceTypeLabel('feed')).toBe('Website');
    expect(sourceTypeLabel('instagram')).toBe('Instagram');
  });
});

describe('compact group names on the Sources page', () => {
  const groups: SourceGroupModel[] = [
    { id: 'afisha', containerId: 'c', name: 'Afisha Media Group', shortName: 'Afisha' },
    { id: 'teplo', containerId: 'c', name: 'Teplo Home Bakery', shortName: null },
  ];
  const [afisha, teplo] = galleryGroupsOf(groups, []);

  it('gives each gallery group its full name and its label', () => {
    expect(afisha).toMatchObject({ name: 'Afisha Media Group', label: 'Afisha' });
    expect(teplo).toMatchObject({ name: 'Teplo Home Bakery', label: 'Teplo Home Bakery' });
  });

  it('prints the label on the tile and the section heading, the full name as the title', () => {
    const section = mount(SourceGroupSection, {
      props: { group: afisha!, sources: [], view: 'cards', isExpanded: true },
    });
    const heading = section.get('h3');
    expect(heading.text()).toBe('Afisha');
    expect(heading.attributes('title')).toBe('Afisha Media Group');
    const plain = mount(SourceGroupSection, {
      props: { group: teplo!, sources: [], view: 'cards', isExpanded: true },
    });
    expect(plain.get('h3').text()).toBe('Teplo Home Bakery');
    expect(plain.get('h3').attributes('title')).toBeUndefined();

    const tile = mount(SourceGroupTile, { props: { group: afisha! } });
    expect(tile.get('h3').text()).toBe('Afisha');
    expect(tile.get('article').attributes('aria-label')).toBe('Afisha Media Group');
  });
});
