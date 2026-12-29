import { codeToWords } from '../../to-extract/foundation/formatters/Text';

/** The word a vocabulary holds for a code of the server, or nothing. */
export function wordIn(vocabulary: Readonly<Record<string, string>>, code: string) {
  return Object.hasOwn(vocabulary, code) ? vocabulary[code] : undefined;
}

/** The words a vocabulary holds for a code of the server; one it does not know yet reads as its code split into words. */
export function wordsOfCode(vocabulary: Readonly<Record<string, string>>, code: string) {
  return wordIn(vocabulary, code) ?? codeToWords(code);
}
