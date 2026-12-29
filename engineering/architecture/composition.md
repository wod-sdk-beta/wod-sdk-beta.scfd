# Runtime composition

This repository owns the API, engine, extension contracts and the source readers. Hosting registers the generic readers,
bound to no source, and `Scfd.Api` adds Afisha's and OLX's, each bound to its own. Pipeline instances are registry data returned by the authenticated API.

## Standalone UI

From `engineering/codebase/scfd.frontend-services`:

```sh
pnpm install --frozen-lockfile
pnpm dev:demo
```

Demo mode injects an in-memory `ScfdClient` with synthetic sources, editable pipelines, posts, run transitions, adapter
metadata, resumable delivery, the AI's reading of Afisha.uz's posts and four subjects with their years, posts and
calendar (`apps/web/src/integration/demo/DemoAiData.ts`). Changes live in one tab; Reset demo creates a fresh instance.
It answers in the reader's language with the server's own words, and leaves its synthetic content as written. It makes
no backend, source or provider requests and needs no API key. Demo activation is a build/dev mode, never a URL
parameter.

For real runtime development, set `VITE_API_TARGET` and use `pnpm dev:http`. The development proxy forwards API calls
to that local API. An embedding frontend wraps its pages in `ScfdConsoleProvider` from
`@wod-sdk-beta/fe-scfd/admin`, which may take its own `ScfdClient`, and places the page panels
`@wod-sdk-beta/fe-scfd/admin` exports (`packages/fe-scfd/src/admin/index.ts`) on its own routes: `HomePanel`,
`ContentSourcesGallery`, `AvailableContentSources`, `ContentSourcePanel`, `RunAuditPanel`, `PipelinesPanel`, `PipelinePanel`, `PostPanel`,
`ProcessedPostPanel`, `SubjectsPanel`, `SubjectPanel`, `SubscribersPanel`, `AccessPanel`, `ContentSourceImagePolicyPanel`,
`ScfdConnectPanel`. The optional `connectionManaged` prop leaves connection ownership with that caller. The demo uses it so its
synthetic client cannot be replaced by an accidental real API connection.

## Shared service access

Operator and product backends exchange separate client credentials for scoped service tokens. Products own their
user sign-in and any views they build on the API. [Deployment settings](../deployment/deployment.md#shared-api-access)

## Adapter discovery

`GET /api/content-sources/{contentSourceId}/capabilities` returns the selected adapter, supported work kinds, local readiness and
a declarative scope schema. It reads the same [reader binding](../codebase/scfd.backend-services/packages/Module/Engine/engine.md#reader-binding) as run planning. Any authenticated SCFD caller reads
any source, since tenants share one pool; an unknown id returns 404. No source/provider request is made.

Adapters optionally implement `IContentSourceConfigurationProvider`. Without one, the runtime supplies generic URL/query
guidance. Without an installed adapter, readiness is `unavailable` and operations are empty.

The shared console displays this metadata, applies URL requirements/guidance, and prevents newly enabling unsupported
schedule kinds. Existing unsupported schedules can be disabled. A profile's **Capture now**, and turning on a section
that has no pipeline, require locally configured capture capability. Scope schemas describe inputs; server-side validation,
pacing and refusal handling remain authoritative. Readiness is local configuration evidence, not confirmation
of remote access.

Metadata contains labels, schemas and readiness messages. It contains no credential/session values or implementation
source. A host owns its connections; source-specific execution code is never loaded into the browser.

## Artifact boundary

`apps/web/dist` includes `scfd-console.json`: contract `scfd.console.v1`, app version and optional source
revision for standalone builds.

Source readers, provider clients and their configuration live in `sources/`. The OLX reader (`Scfd.Sources.Olx`) and the
`Scfd.Collection` projects there are packable; the rest ship only inside the image. No extension repository pins an SCFD
revision.
