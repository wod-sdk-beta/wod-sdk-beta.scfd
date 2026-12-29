import { wordsOfCode } from './CodeWords';
import { consoleTexts } from './ConsoleLanguage';

/** What a revision changed, in words: `created` reads `first collection`, fields `the place and the dates changed`. */
export function updatedWords(updatedFields: readonly string[]) {
  const texts = consoleTexts().posts.revisions;
  if (!updatedFields.length) return texts.none;
  if (updatedFields.includes('created')) return texts.first;
  const parts = [...new Set(updatedFields.map((field) => wordsOfCode(texts.fields, field)))];
  const list = parts.length > 1 ? texts.and(parts.slice(0, -1).join(', '), parts.at(-1)!) : parts[0]!;
  return texts.changed(list);
}
