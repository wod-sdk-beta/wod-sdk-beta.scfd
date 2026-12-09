# ScfdAdapters.Module

Source composition over Scfd.Module: Afisha, ANONS, CAEx, Craftfair/Hunarmand, Uzexpocentre, the Telegram preview
reader (`telegram-preview`, one source per channel, type `Telegram`, URL `https://t.me/{username}`), the registry's
generic routes (`generic-feed`, `generic-page`, `generic-site`, over the generic readers), a capture cadence per
profile (cron `0 1,7,13,19 * * *` in `Asia/Tashkent` unless a profile names its own), the
`ocharo-fashion-v1` delivery filter (rules), the `ocharo-relevance-v1` filter (rules plus a post the model tagged
`type:event` and `domain:style-fashion` at a score of 0.5 or above; `engineering/development/post-tags.md` § No relevance
verdict), Ocharo's one
selector, `ocharo-selector.json` (`OcharoSelector`: the clauses it follows and the registry publishers whose posts count,
or `followRegistry` for every provisioned publisher, resolved to a container's post publishers at setup) and explicit
repeatable source setup (`Ocharo/`); every marketplace site's listings (the readers: `engineering/architecture/package-registry.md`
§ Source readers), the `marketplace-listing-v1` filter and repeatable marketplace profiles such as Haven's (`Marketplace/`,
`AddScfdListingPostSources`, `MarketplaceProvisioner`).

Not packable: `Scfd.Api` references this project and the image ships it.

```csharp
// After the SCFD engine, readers, posts and delivery registrations:
services.AddOcharoEventPostSources();
// Explicit operator operation, through a scope:
await provisioner.EnsureAsync(shouldEnableSchedules: false);
// The same, plus the tenant's `ocharo-events` selector subscription (it follows every publisher the container provisions):
await provisioner.EnsureAsync(selector: true);
```

`MarketplaceProvisioner.EnsureAsync` takes the collected sources' model-processing mode (`marketplace setup --model-processing
off|manual|auto`; `isAiAllowed` is the alias that opens `off` sources to `auto`); import-only sources stay `off`.

`selector: true` creates `ocharo-events` once and keeps it as it is afterwards, so a client's edits survive;
`shouldResetSelector: true` puts the file's selector back as a selector change by `ocharo setup`, and a file equal to the stored
selector keeps the version. The per-pipeline `ocharo-fashion-v1` subscriptions keep being created beside it until they retire.

Uses SCFD's migrations and PostgreSQL. It declares no schema of its own or example capability.
