import { PostPublisherKeyMaxLength, PostPublisherKeyPattern, type PostPublisherModel } from '../../contracts';

/** Why the service would refuse a typed publisher key; nothing for a usable one, or for an empty field. */
export function postPublisherKeyError(key: string): string | undefined {
  if (!key) return undefined;
  if (key.length > PostPublisherKeyMaxLength) return `A key has at most ${PostPublisherKeyMaxLength} characters.`;
  return PostPublisherKeyPattern.test(key)
    ? undefined
    : 'A key is lowercase letters a–z and digits, joined by single underscores.';
}

/** What a New publisher form says when the pool already held the publisher the service answered. */
export function existingPostPublisherWords(publisher: PostPublisherModel) {
  return `No publisher was created: ${publisher.name} (key ${publisher.key}) already exists.`;
}
