import { ArrowUpRight, Megaphone, MegaphoneOff, Network, ZoomIn } from 'lucide-vue-next';
import { describe, expect, it } from 'vitest';
import { Glyphs, kindGlyphOf, sectionGlyphOf } from '../src/admin/scfdConsole/PostGlyphs';
import { contentSourceSections } from '../src/admin/scfdConsole/ContentSourceSections';
import type { ContentSourceCapabilitiesModel } from '../src/contracts';

describe('post pill glyphs', () => {
  it('draws a post kind with its own glyph, the catch-all for any other', () => {
    expect(kindGlyphOf('event')).toBe('event');
    expect(kindGlyphOf('article')).toBe('article');
    expect(kindGlyphOf('listing')).toBe('offer');
    expect(kindGlyphOf('other')).toBe('other');
    expect(kindGlyphOf('anything-new')).toBe('other');
  });

  it('reads a section’s glyph from the topic its key or path names', () => {
    expect(sectionGlyphOf('exhibitions')).toBe('exhibition');
    expect(sectionGlyphOf('/ru/fashion')).toBe('fashion');
    expect(sectionGlyphOf('theatre')).toBe('theatre');
    expect(sectionGlyphOf('concerts')).toBe('concert');
    expect(sectionGlyphOf('events')).toBe('event');
    expect(sectionGlyphOf('apartments-rent')).toBe('section');
  });

  it('maps every glyph name to a lucide component, never a pasted path', () => {
    for (const glyph of Object.values(Glyphs)) expect(typeof glyph).toBe('function');
    expect(Glyphs.posted).toBe(Megaphone);
    expect(Glyphs.collected).toBe(ZoomIn);
    expect(Glyphs.deleted).toBe(MegaphoneOff);
    expect(Glyphs.external).toBe(ArrowUpRight);
    expect(Glyphs.publisher).toBe(Network);
  });
});

describe('section names and languages', () => {
  const capabilities = (sections: object[]) =>
    ({
      canScopeByPath: true,
      configuration: { scopeSchema: { sections } },
    }) as unknown as ContentSourceCapabilitiesModel;

  it('keeps the name apart from the language when a page is listed in two', () => {
    const [russian, uzbek, theatre] = contentSourceSections(
      capabilities([
        { label: 'Fashion', url: 'https://example.test/ru/fashion', locale: 'ru' },
        { label: 'Fashion', url: 'https://example.test/uz/fashion', locale: 'uz' },
        { label: 'Theatre', url: 'https://example.test/ru/theatre', locale: 'ru' },
      ]),
    );
    expect(russian).toMatchObject({ name: 'Fashion', label: 'Fashion · Russian', locale: 'ru' });
    expect(uzbek).toMatchObject({ name: 'Fashion', label: 'Fashion · Uzbek', locale: 'uz' });
    expect(theatre).toMatchObject({ name: 'Theatre', label: 'Theatre', locale: 'ru' });
  });
});
