# decisions/

One ADR per decision, `NNNN-{slug}.md`, once a decision needs more than a line; this lead doc lists them. Decisions
that span capabilities live in wod-ws/docs/platform-decisions.md. Dated product decisions: `product/context.md`.

- One repository owns the contracts, engine, persistence, HTTP API, console and the named source readers; one image
  ships them (2026-11-12, events-integration #63).
- The NuGet family and `fe-scfd` stay the published surface; the source readers are not packages, except OLX's reader, split
  out later as `Scfd.Sources.Olx` ([package registry](../package-registry.md#source-readers)).
- The source host composes Hosting rather than copying its controllers or authentication. It is the only deployed host:
  the generic `Harvest.Api` was removed in v0.2.1, and the E2E and Conformance tiers boot the source host.
  `Scfd.RealEstate.Api` runs listing search as a separate process that is not deployed yet
  (`packages/Module/Search/search.md`).
- Provider routes and supplied sessions are explicit, origin-scoped and disabled by default; a route stays fixed per
  source origin, never a rotating pool past a site's limits.
- Ocharo setup preserves operator choices and starts no schedule unless asked; candidates go to Events, which
  classifies them (events-integration #53).
- AI processing is an operator switch, not subscriber demand (2026-11-28; decided, not built). "scfd handles what is
  turned on, what's not, and this doesn't depend on subscribers, so operators handle it, if subscribers subscribe to
  source that's not turned on- it's still ok". Operators alone turn sources, categories and AI processing (tagging,
  extraction) on or off; a subscription switches nothing on, and one to a source or category that is off is valid
  and delivers nothing until an operator turns it on. Changes later: extraction demand from selectors and
  `Scfd:Processing:Extraction:Wanted` go away.
- SCFD's tables live in the Postgres schema `scfd` with plain names, not `public.harvest_*` (2026-11-28). "`harvest_`
  is the old code name of the package. It only keeps SCFD's tables apart in a shared database. SCFD can be embedded in
  a product's database, and REMI will share SCFD's Postgres. Better: a Postgres schema `scfd` with plain names".
  Migration `032-scfd-schema` moves them, `033-scfd-object-names` takes the prefix out of constraint and index names,
  and the migrator's history is `public.scfd_migration_history` (`packages/Module/Migrations/migrations.md` § Schema).
  The unified listings table will be `scfd.residential`.
