import { afterEach, describe, expect, it } from 'vitest';
import { consoleLanguage } from '@wod-sdk-beta/fe-scfd/admin';
import { brokenTexts, textsOf, untranslated } from '../../../packages/fe-scfd/tests/TextRules';
import { LanguageKey, shellLanguage, shellTexts } from '../src/application/language/ShellLanguage';
import { EnglishShell } from '../src/application/language/texts/EnglishShell';
import { RussianShell } from '../src/application/language/texts/RussianShell';
import { UzbekShell } from '../src/application/language/texts/UzbekShell';
import { documentTitleOf, routes } from '../src/bootstrap/router/Routes';
import { ConsoleSections } from '../src/presentation/shell/ConsoleDestinations';

/** Texts that rightly read the same as in English, by their path. */
const SameAsEnglish = new Set(['versions.api', 'post']);

const english = textsOf(EnglishShell);

afterEach(async () => {
  await shellLanguage.choose('en');
  localStorage.clear();
});

describe('the shell texts', () => {
  it('hold no empty text, render every value and are translated in full', () => {
    const [russian, uzbek] = [textsOf(RussianShell), textsOf(UzbekShell)];
    expect([english, russian, uzbek].flatMap(brokenTexts)).toEqual([]);
    const inRussian = new Set([...SameAsEnglish].filter((path) => path === 'versions.api'));
    expect(untranslated('ru', russian, english, inRussian)).toEqual([]);
    expect(untranslated('uz', uzbek, english, SameAsEnglish)).toEqual([]);
  });
});

describe('the language of the app', () => {
  it('follows a choice in the navigation, the page titles and the console, and keeps it', async () => {
    const titles = () => ConsoleSections.flatMap((section) => section.destinations.map((item) => item.label));
    const home = routes[0]!.children![0]!;
    const place = { meta: home.handle } as unknown as Parameters<typeof documentTitleOf>[0];
    expect(titles()[0]).toBe('Home');
    expect(documentTitleOf(place)).toBe('Home · SCFD');
    await expect(shellLanguage.choose('ru')).resolves.toBe(true);
    expect(titles()).toContain('Подписчики');
    expect(documentTitleOf(place)).toBe('Главная · SCFD');
    expect(shellTexts().nav.more).toBe('Ещё');
    expect(consoleLanguage()).toBe('ru');
    expect(localStorage.getItem(LanguageKey)).toContain('ru');
  });
});
