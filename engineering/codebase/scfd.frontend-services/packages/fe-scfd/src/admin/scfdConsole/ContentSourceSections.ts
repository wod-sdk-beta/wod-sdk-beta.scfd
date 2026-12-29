import type { ContentSourceCapabilitiesModel } from '../../contracts';
import { consoleLanguage, consoleTexts } from './ConsoleLanguage';

/** The `Intl.DisplayNames` type that names a language. @internal */
const LanguageDisplayType: Intl.DisplayNamesType = 'language';

/** The slashes at the end of a path. @internal */
const TrailingSlashes = /\/+$/;

/** One part of a source an adapter lists, such as a page of upcoming events. */
export interface ContentSourceSection {
  /** How the console names it; with the language added when the adapter lists the same page in several. */
  readonly label: string;
  /** The section's name as the adapter lists it, with no language: `Fashion`. */
  readonly name?: string;
  readonly url: string;
  readonly locale?: string;
  readonly isRestrictedToPath?: boolean;
}

function isContentSourceSection(value: unknown): value is ContentSourceSection {
  if (!value || typeof value !== 'object') return false;
  const section = value as Partial<ContentSourceSection>;
  return (
    typeof section.label === 'string' &&
    typeof section.url === 'string' &&
    /^https?:\/\//i.test(section.url) &&
    URL.canParse(section.url) &&
    (section.locale === undefined || typeof section.locale === 'string') &&
    (section.isRestrictedToPath === undefined || typeof section.isRestrictedToPath === 'boolean')
  );
}

/** The locale code of a post whose language is undetermined. @internal */
export const UndeterminedLanguage = 'und';

/** A locale's name as the runtime writes it in the reader's language; nothing where the runtime cannot. @internal */
function writtenName(locale: string) {
  const language = consoleLanguage();
  // A runtime without the language would answer in the browser's own.
  if (!Intl.DisplayNames.supportedLocalesOf(language).length) return undefined;
  try {
    return new Intl.DisplayNames([language], { type: LanguageDisplayType }).of(locale);
  } catch {
    return undefined;
  }
}

/** Names a locale in the reader's language, such as `ru` → `Russian`; an unknown code reads as itself. @internal */
export function languageName(locale: string) {
  return consoleTexts().settings.languageNames[locale] ?? writtenName(locale) ?? locale;
}

/** Names a section among its source's others; one that shares its label with another reads with its language. */
export function sectionWords(
  { label, locale }: { readonly label: string; readonly locale?: string },
  all: readonly { readonly label?: string }[],
) {
  const isShared = all.filter((section) => section.label === label).length > 1;
  return isShared && locale ? `${label} · ${languageName(locale)}` : label;
}

/** Uses section metadata only on a runtime that enforces its path. */
export function contentSourceSections(capabilities?: ContentSourceCapabilitiesModel): readonly ContentSourceSection[] {
  const listed = capabilities?.configuration.scopeSchema.sections;
  const sections =
    capabilities?.canScopeByPath === true && Array.isArray(listed) ? listed.filter(isContentSourceSection) : [];
  return sections.map((section) => ({ ...section, name: section.label, label: sectionWords(section, sections) }));
}

export function sameSection(url: string, sectionUrl: string) {
  if (!URL.canParse(url)) return false;
  const current = new URL(url);
  const section = new URL(sectionUrl);
  current.searchParams.sort();
  section.searchParams.sort();
  return (
    current.origin === section.origin &&
    current.pathname.replace(TrailingSlashes, '') === section.pathname.replace(TrailingSlashes, '') &&
    current.search === section.search
  );
}
