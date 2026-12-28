import { capitalize } from '@wod-sdk-beta/fe/foundation/formatters';

/** The boundary between a lower-case and an upper-case letter: `rateLimited`. @internal */
const CamelCaseBoundary = /([a-z])([A-Z])/g;

/** The underscores and dashes a code joins words with. @internal */
const WordSeparators = /[_-]+/g;

/** The punctuation that ends a sentence. @internal */
const SentenceEnd = /[.!?…]$/;

/** A code (`pageLimit`, `rate_limited`) as lower-case words. */
export function codeToWords(code: string) {
  return code.replace(CamelCaseBoundary, '$1 $2').replace(WordSeparators, ' ').trim().toLowerCase();
}

/** Makes one sentence of a message, with a capital first letter and a closing stop; blank stays blank. */
export function toSentence(text: string) {
  const trimmed = text.trim();
  if (!trimmed) return '';
  const capital = capitalize(trimmed);
  return SentenceEnd.test(capital) ? capital : `${capital}.`;
}
