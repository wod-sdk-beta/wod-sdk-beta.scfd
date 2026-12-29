/** The counts every text with a value is rendered for: each has its own form in some language. */
const Counts = [0, 1, 2, 5, 21];

type Text = readonly [path: string, text: string];

/** Every text of a module by its path; one with values is rendered for each count. */
export function textsOf(node: unknown, path = ''): Text[] {
  if (typeof node === 'string') return [[path, node]];
  if (typeof node === 'function')
    return Counts.map((count) => [`${path}(${count})`, String(node(...Array(node.length || 1).fill(count)))]);
  return Object.entries(node as object).flatMap(([key, value]) => textsOf(value, path ? `${path}.${key}` : key));
}

const found = (texts: readonly Text[], isWrong: (text: string, path: string) => boolean) =>
  texts.filter(([path, text]) => isWrong(text, path)).map(([path, text]) => `${path}: ${text}`);

/** Texts that are empty or lost a value. */
export const brokenTexts = (texts: readonly Text[]) =>
  found(texts, (text) => !text.trim() || /undefined|null|NaN|\[object/.test(text));

/** Texts left in English, in a wrong script or with a curly apostrophe; `same` names those that rightly match. */
export function untranslated(
  language: 'ru' | 'uz',
  texts: readonly Text[],
  english: readonly Text[],
  same: ReadonlySet<string>,
) {
  const source = new Map(english);
  return found(texts, (text, path) => {
    if (language === 'uz' && /[а-яё‘’ʻʼ`]/i.test(text)) return true;
    // A rendered text goes by its path without the count.
    if (same.has(path.replace(/\(\d+\)$/, ''))) return false;
    return source.get(path) === text || (language === 'ru' && !/[а-яё]/i.test(text));
  });
}
