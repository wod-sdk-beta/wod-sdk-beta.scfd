import { codeToWords } from '../../to-extract/foundation/formatters/Text';

/** The part of a post a changed field names. @internal */
const FieldWords: Readonly<Record<string, string>> = {
  title: 'the title',
  text: 'the text',
  type: 'the kind',
  formatType: 'the format',
  author: 'the author',
  prices: 'the offers',
  postedAt: 'the posted date',
  dates: 'the dates',
  location: 'the place',
  contacts: 'the contacts',
  media: 'the images',
  links: 'the links',
  sourceTags: 'the tags',
  tags: 'the tags',
  language: 'the language',
  extras: 'other details',
};

/** What a revision changed, in words: `created` reads `first collection`, fields `the place and the dates changed`. */
export function updatedWords(updatedFields: readonly string[]) {
  if (!updatedFields.length) return 'no recorded change';
  if (updatedFields.includes('created')) return 'first collection';
  const parts = [...new Set(updatedFields.map((field) => FieldWords[field] ?? codeToWords(field)))];
  const list = parts.length > 1 ? `${parts.slice(0, -1).join(', ')} and ${parts.at(-1)}` : parts[0]!;
  return `${list} changed`;
}
