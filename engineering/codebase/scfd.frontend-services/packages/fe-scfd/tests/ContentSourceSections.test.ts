import { describe, expect, it } from 'vitest';
import type { ContentSourceCapabilitiesModel } from '../src/contracts';
import { contentSourceSections, languageName } from '../src/admin/scfdConsole/ContentSourceSections';

function capabilities(sections: unknown[]) {
  return {
    contentSourceId: 'source',
    workTypes: ['capture'],
    canScopeByPath: true,
    configuration: { displayName: 'Afisha', readinessType: 'ready', scopeSchema: { sections } },
  } as unknown as ContentSourceCapabilitiesModel;
}

describe('source sections', () => {
  it('reads a code no language is known by as itself', () => {
    expect(languageName('qqq')).toBe('qqq');
  });

  it('names a label listed in two languages by its language, and leaves a single label alone', () => {
    const sections = contentSourceSections(
      capabilities([
        { label: 'Fashion', url: 'https://www.afisha.uz/ru/fashion', locale: 'ru' },
        { label: 'Fashion', url: 'https://www.afisha.uz/uz/fashion', locale: 'uz' },
        { label: 'Theatre', url: 'https://www.afisha.uz/ru/theatre', locale: 'ru' },
      ]),
    );

    expect(sections.map((item) => item.label)).toEqual(['Fashion · Russian', 'Fashion · Uzbek', 'Theatre']);
  });
});
