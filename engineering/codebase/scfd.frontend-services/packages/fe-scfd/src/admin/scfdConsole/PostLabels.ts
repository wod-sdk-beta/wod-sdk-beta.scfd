import { wordsOfCode } from './CodeWords';
import { consoleTexts } from './ConsoleLanguage';

/** A post's kind in words, as its pill says it; a kind with no words yet reads as its own code in words. */
export function postKindWords(kind: string) {
  return wordsOfCode(consoleTexts().posts.kinds, kind);
}

/** Defines the labels a post card can carry that a list filter may state. */
export const PostLabel = {
  /** Refers to the kind label. */
  Kind: 'kind',
  /** Refers to the section label. */
  Section: 'section',
  /** Refers to the language label. */
  Language: 'language',
  /** Refers to the removed label. */
  Removed: 'removed',
} as const;

export type PostLabel = (typeof PostLabel)[keyof typeof PostLabel];

/** Which card labels each list filter states by its value; section and language filter independently. */
export const FilterLabels: Readonly<Record<string, readonly PostLabel[]>> = {
  kind: [PostLabel.Kind],
  section: [PostLabel.Section],
  language: [PostLabel.Language],
  state: [PostLabel.Removed],
};

/** The labels every shown card would repeat, so the card can drop them: those of a filter with one value selected. */
export function labelsStatedBy(selected: Readonly<Record<string, readonly string[]>>): ReadonlySet<PostLabel> {
  const stated = new Set<PostLabel>();
  for (const [filter, values] of Object.entries(selected)) {
    if (values.length !== 1) continue;
    for (const label of FilterLabels[filter] ?? []) stated.add(label);
  }
  return stated;
}
