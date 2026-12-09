import { describe, expect, it } from 'vitest';
import type { PostSourceCapabilitiesModel } from '../src/contracts';
import { postSourceSections } from '../src/admin/scfdConsole/PostSourceSections';

function capabilities(sections: unknown[]) {
  return {
    postSourceId: 'source',
    workTypes: ['capture'],
    canScopeByPath: true,
    configuration: { displayName: 'Afisha', readinessType: 'ready', scopeSchema: { sections } },
  } as unknown as PostSourceCapabilitiesModel;
}

describe('source sections', () => {
  it('names a label listed in two languages by its language, and leaves a single label alone', () => {
    const sections = postSourceSections(
      capabilities([
        { label: 'Fashion', url: 'https://www.afisha.uz/ru/fashion', locale: 'ru' },
        { label: 'Fashion', url: 'https://www.afisha.uz/uz/fashion', locale: 'uz' },
        { label: 'Theatre', url: 'https://www.afisha.uz/ru/theatre', locale: 'ru' },
      ]),
    );

    expect(sections.map((item) => item.label)).toEqual(['Fashion · Russian', 'Fashion · Uzbek', 'Theatre']);
  });
});
