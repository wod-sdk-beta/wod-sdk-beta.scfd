# Precompressed files

*Last updated: 2026-12-29*

> A static file with a compressed copy beside it is answered from that copy, made once at build time.
> Purpose — smaller first loads and no compression work per request; bound for the runtime's `src/Web/Compression/`.

```csharp
app.UsePrecompressedStaticFiles(); // before anything that serves the web root
```

The build writes `{file}.br` and `{file}.gz` beside `{file}`; a file without a copy is served as before.

## The answer

- a `GET` or `HEAD` of a web root file takes the copy whose coding the caller rates highest; `br` wins a tie
- `*` covers a coding the header does not name; a quality of `0` refuses; a coding rated below a named `identity` is not taken
- no `Accept-Encoding`, or one that takes neither copy, gets the file itself, also under `identity;q=0`: never `406`
- the content type, cache headers and document routes are the file's: static files still asks for the file by its name
- `Content-Encoding` names the coding; `Content-Length`, `ETag`, `Last-Modified` and ranges are the copy's, so each coding has its own tag
- every answer of a file that has a copy varies by `Accept-Encoding`
- response compression leaves an answer with `Content-Encoding` as it is

## What is left alone

- a copy older than its file: it holds an earlier build's bytes
- a copy asked for by its own name: the host answers it as any file (static files know `.gz`, not `.br`)
- a path outside the web root: the files underneath refuse it
- a file read for anything but the request's own `GET` or `HEAD`: a host reading its web root gets the file
- an empty web root

## Why the web root's file provider

`UseStaticFiles` and SPA hosting keep their options to themselves and ask the web root's provider for the file, the
shell of a deep link included. Choosing the copy there keeps their headers, conditional requests and ranges.
`MapStaticAssets` serves copies only from a manifest of the .NET build, which files added to a published host are not in.

## At the move

SPA hosting can hand the provider to its own static files and register the request itself, so a host calls nothing.
