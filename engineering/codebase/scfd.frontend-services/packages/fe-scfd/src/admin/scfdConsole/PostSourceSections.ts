import type { PostSourceCapabilitiesModel } from '../../contracts';

/** The `Intl.DisplayNames` type that names a language. @internal */
const LanguageDisplayType: Intl.DisplayNamesType = 'language';

/** The slashes at the end of a path. @internal */
const TrailingSlashes = /\/+$/;

/** One part of a source an adapter lists, such as a page of upcoming events. */
export interface PostSourceSection {
  /** How the console names it; with the language added when the adapter lists the same page in several. */
  readonly label: string;
  /** The section's name as the adapter lists it, with no language: `Fashion`. */
  readonly name?: string;
  readonly url: string;
  readonly locale?: string;
  readonly isRestrictedToPath?: boolean;
}

function isPostSourceSection(value: unknown): value is PostSourceSection {
  if (!value || typeof value !== 'object') return false;
  const section = value as Partial<PostSourceSection>;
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

/** Names a locale in English, such as `ru` → `Russian`; an unknown code reads as itself. @internal */
export function languageName(locale: string) {
  try {
    return new Intl.DisplayNames(['en'], { type: LanguageDisplayType }).of(locale) ?? locale;
  } catch {
    return locale;
  }
}

/**
 * Uses section metadata only on a runtime that enforces its path. A label the adapter lists more than once, such as
 * the same page in two languages, reads with its language (`Fashion · Russian`), so no two sections look alike.
 */
export function postSourceSections(capabilities?: PostSourceCapabilitiesModel): readonly PostSourceSection[] {
  const listed = capabilities?.configuration.scopeSchema.sections;
  const sections =
    capabilities?.supportsPathScope === true && Array.isArray(listed) ? listed.filter(isPostSourceSection) : [];
  const repeated = new Set(
    sections.map((item) => item.label).filter((label, index, all) => all.indexOf(label) !== index),
  );
  return sections.map((item) =>
    repeated.has(item.label) && item.locale
      ? { ...item, name: item.label, label: `${item.label} · ${languageName(item.locale)}` }
      : { ...item, name: item.label },
  );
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
