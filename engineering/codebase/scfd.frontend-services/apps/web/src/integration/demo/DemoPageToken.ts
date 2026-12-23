/** Every plus sign. @internal */
const PlusSigns = /\+/g;

/** Every slash. @internal */
const Slashes = /\//g;

/** The padding at the end of a base64 text. @internal */
const TrailingPadding = /=+$/;

/** Every dash. @internal */
const Dashes = /-/g;

/** Every underscore. @internal */
const Underscores = /_/g;

/** Writes the opaque token that continues after a row: base64url of its sort keys, as the service's keyset tokens are. */
export function pageTokenOf(keys: readonly string[]): string {
  return btoa(JSON.stringify(keys)).replace(PlusSigns, '-').replace(Slashes, '_').replace(TrailingPadding, '');
}

/** Reads a token back to its `count` sort keys; `undefined` for one no page answered with. */
export function readPageToken(token: string, count: number): readonly string[] | undefined {
  try {
    const keys: unknown = JSON.parse(atob(token.replace(Dashes, '+').replace(Underscores, '/')));
    return Array.isArray(keys) && keys.length === count && keys.every((key) => typeof key === 'string')
      ? keys
      : undefined;
  } catch {
    return undefined;
  }
}
