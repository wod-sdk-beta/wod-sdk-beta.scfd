/** The scheme and a leading `www.` of an address. @internal */
const AddressPrefix = /^[a-z][a-z\d+.-]*:\/\/(www\.)?/i;

/** An asset's own route under its source. @internal */
const ContentSourceAssetPath = /^\/api\/content-sources\/[a-f0-9-]{36}\/assets\/[a-f0-9-]{36}$/i;

/** An inline image: `data:image/png;base64,…`. @internal */
const ImageDataUrl = /^data:image\/(png|jpeg|gif|webp|avif|svg\+xml)[;,]/i;

/** A trailing slash. @internal */
const TrailingSlash = /\/$/;

/** A public web address to link out to — `http` or `https`, with no credentials — or nothing. */
export function webUrlOf(value?: string) {
  if (!value) return undefined;
  try {
    const url = new URL(value);
    return ['http:', 'https:'].includes(url.protocol) && !url.username && !url.password ? url.href : undefined;
  } catch {
    return undefined;
  }
}

/** A source's address without its scheme, a leading `www.` and a closing slash: `example.uz/events`. */
export function addressOf(url: string) {
  return url.replace(AddressPrefix, '').replace(TrailingSlash, '');
}

/** An image address the console may draw: a public web address or an inline raster or SVG image; else nothing. */
export function imageSrcOf(value?: string) {
  if (!value) return undefined;
  if (ContentSourceAssetPath.test(value)) return value;
  if (ImageDataUrl.test(value)) return value;
  try {
    const url = new URL(value);
    return ['http:', 'https:'].includes(url.protocol) && !url.username && !url.password ? url.href : undefined;
  } catch {
    return undefined;
  }
}
