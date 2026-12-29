# SCFD deployment

*Last updated: 2026-12-29*

One image, one host: `Scfd.Api` runs the capture and delivery API, the worker and the source readers, and
serves the console on the same origin. Wheelhouse deploys it as product `harvest`, service `harvest` (`deploy.yml`);
the dev SCFD runs this image.

## Local Compose

A `Development` start applies pending migrations by itself. A store an earlier release filled is refused:
[start a new one](#start-a-new-store).

Before switching a populated instance or lane to PostgreSQL 19, stop its writers and dump the old database.
Restore into a fresh volume. Preserve the migration history and events, then check search and route lookups before
restarting workers. Keep the original volume until verification succeeds.

A dump keeps each event's transaction number (`tx`) but not the cluster's transaction counter. Both event feeds (a
subscription's pull and `GET /api/subjects/events`) read only rows below that counter, so a restored store hides
events, and a subscriber's saved cursor skips every event written until the counter passes it. `pg_upgrade` keeps the
counter. After a dump and restore, once the migrations have run and before any worker starts, move it past the stored
numbers with `psql` in autocommit. Until then a host refuses to start, its own verbs refuse to run, and both name each
feed that is behind; `migrate check` does not report it:

```sql
SET synchronous_commit = off;
DO $$
DECLARE
    stored xid8 := greatest((SELECT max(tx) FROM scfd.subscription_event), (SELECT max(tx) FROM scfd.subject_events));
BEGIN
    WHILE pg_current_xact_id() <= stored LOOP
        COMMIT;
    END LOOP;
END $$;
```

From `engineering/deployment/`, copy `.env.example` to the ignored `.env` and set independent local values; generate
an operator key with `printf 'hv_%s\n' "$(openssl rand -hex 16)"`.

```sh
cd engineering/deployment
docker compose up -d --build --wait
curl --fail http://127.0.0.1:8397/health
curl --fail http://127.0.0.1:8397/api/system/status
```

- Compose project `scfd`: `database` (PostgreSQL 19, named volume `sources-database`) and `scfd` (the image,
  built from `engineering/codebase`), both `restart: unless-stopped`; the API binds loopback only. Development boot
  applies the migrations. The console answers at `http://127.0.0.1:8397/` and asks for the operator key.
- For an application-only update, reuse its Compose project and database volume.
- Two local instances: separate project names (`-p`) and env files, each with its own password, operator key and
  `SCFD_HTTP_PORT`; start both with `SCFD_WORKER_ENABLED=false` while configuring (the engine and the source media
  worker then read nothing from source hosts).
- Compose fixes CAPTCHA off; the rest comes from `.env`:

| Variable | Default | Sets |
|---|---|---|
| `SCFD_DB_PASSWORD` · `SCFD_OPERATOR_KEY` | required | the database password · `Scfd:Operator:ApiKey` (`hv_` + 32 letters and digits) |
| `SCFD_DB_NAME` · `SCFD_DB_USER` | `harvest_sources` · `harvest` | the local database |
| `SCFD_HTTP_PORT` | `8397` | the loopback port |
| `SCFD_WORKER_ENABLED` | `true` | `Scfd:Worker:Enabled` |
| `SCFD_SOURCE_AUDIENCE` | `internal` | `Scfd:Sources:Audience` (§ Source profiles) |
| `SCFD_INTEGRATIONS_ENABLED` | `false` | `Scfd:Integrations:Enabled` |
| `SCFD_OLX_PROXY_PROFILE` · `SCFD_PROXY_PROFILES_JSON` | empty | `Scfd:Integrations:{OlxProxyProfile,ProxyProfilesJson}` |
| `SCFD_OLX_PROXY_{SERVER,USERNAME,PASSWORD}` | empty | `Scfd:Integrations:OlxProxy:*`, the inline alternative to a profile |
| `SCFD_FILES_URL` · `SCFD_FILES_KEY` | required · empty | `Scfd:Assets:Files:{BaseAddress,ApiKey}` (§ Files service); compose refuses to start without the URL |

## Local lanes

Two local instances that keep running side by side, both from ONE image, `scfd:master-local`, built from the working
tree (`engineering/deployment/local-lanes/`; lead doc `local-lanes/local-lanes.md`):

| Lane | Project | URL | Env file | Data |
|---|---|---|---|---|
| Ocharo (Afisha) | `scfd-lane-ocharo` | `http://127.0.0.1:18451/` | `local-lanes/ocharo/.env` | live: worker on, no schedule, one bounded capture per pipeline from `ocharo setup … --run`; model processing `off` |
| Haven (listings) | `scfd-lane-haven` | `http://127.0.0.1:18452/` | `local-lanes/haven/.env` | a SNAPSHOT of the `harvest-haven-olx` database, taken once; worker off always, no AI key |

- `engineering/scripts/lanes.sh rebuild` after any change builds the image and recreates both lanes (volumes kept);
  `build`, `up`, `status` (health, URL, each console's `version` and `sourceRevision`), `down` and `logs <ocharo|haven>`
  run the parts. `APP_VERSION` is the newest version-track folder plus `-local.<short sha>`.
- The console is built on the host from the working tree's own `node_modules` and copied in
  (`local-lanes/Dockerfile.local`), so the lanes do not run the console stage of the main `Dockerfile`.
- The env files are ignored, each with its own database password and operator key; the console's sign-in asks for the
  lane's key. The Haven snapshot carries live OLX, Joymee and BirBir schedules, so its worker stays off.

## Shared API access

Register one SCFD resource, named `harvest`, in the environment's Identity issuer. On dev that issuer is Ocharo's
Identity; a separate SCFD issuer comes later. The resource's HTTPS URI, including the trailing slash, is the API
audience. Register separate confidential `client_credentials` clients for the operator and each
consumer. Clients request a token with that URI as `resource` and send it as `Authorization: Bearer`.

| Setting | Shared target value |
|---|---|
| `Scfd:ServiceAccess:Enabled` | `true` |
| `Scfd:ServiceAccess:Authority` | HTTPS issuer from Identity discovery |
| `Scfd:ServiceAccess:Audience` | Exact registered resource URI |
| `Scfd:ServiceAccess:ClientGrantsJson` | JSON mapping client IDs to operator or tenant grants |

```json
{
  "harvest-operator": { "isOperator": true, "scopes": ["tenants:manage", "sources:manage"] },
  "haven-supply": { "tenantId": "00000000-0000-0000-0000-000000000001", "scopes": ["events:read"] }
}
```

Replace the sample tenant ID with an active SCFD tenant; for Ocharo's subscriptions it is the `tenantId` that
`ocharo setup` prints. The operator gets only the administration scopes it uses. Each registry scope `{noun}:{verb}`
is registered in Identity as `harvest.{noun}-{verb}`: `harvest.tenants-manage`, `harvest.sources-manage`, `harvest.pipelines-read`, `harvest.pipelines-run`, `harvest.pipelines-manage`,
`harvest.subscriptions-manage`, `harvest.events-read`, `harvest.links-submit`, `harvest.entries-write` and
`harvest.posts-read`. The grant mapping keeps the registry names. SCFD intersects the token's scopes with the grant's
and applies tenant ownership at each endpoint. Consumer credentials belong in each consumer's backend vault. SCFD
needs only the issuer, audience and grant mapping.

## Browser sign-in

Enable `Scfd:Console:IsIdentityEnabled` and serve the console and its `/api` over the same HTTPS origin.
Register a confidential authorization-code client with Identity. Use `{console-origin}/api/identity/callback`
as its callback URI and `{console-origin}/` as its sign-out return URI.

| Setting | Value |
|---|---|
| `Identity:Client:Authority` | The HTTPS Identity issuer |
| `Identity:Client:ClientId` and `Identity:Client:ClientSecret` | The console's server-side client credentials |
| `Identity:Client:CookieName` | A distinct cookie name, such as `__Host-scfd` |
| `Scfd:Console:OperatorSubjectIds` | Exact subject IDs (`sub`) of approved SCFD platform admins |
| `Scfd:Console:OrganizationTenants:{organization-id}` | The organization's active SCFD tenant ID |
| `Scfd:Console:PermissionNamespace` | The Identity client's permission namespace, `harvest` by default |
| `DataProtection:KeysPath` | A persistent, access-restricted key directory shared by replicas |

Grant platform admin access by adding the person's Identity subject to `OperatorSubjectIds`. Platform admins
manage tenants and stored captures and posts. For a client account, bind its active Identity organization to
the SCFD tenant and grant the role the relevant permissions, such as `harvest:pipelines:read` and
`harvest:posts:read`. Clients can also read and subscribe to operator-managed pools with the corresponding
permissions. Only an operator changes, runs, cancels or pauses a pipeline, whatever a client's role grants.
Keep browser sign-in and service clients on separate Identity registrations.

Local boot applies the session cache migration. For a deployed host, run `migrate` with the browser sign-in
settings before starting the host so the SDK's `distributed_cache` set is applied; a Wheelhouse deploy's `migrate`
step does that, since it runs with the service's settings. Keep the console client secret in the vault.

`deploy.yml` routes `/` and `/api` of the `app` site to the host and declares the keys above. Its defaults:
`IsIdentityEnabled` `false`, `ClientId` `harvest-console`, `CookieName` `__Host-scfd` and `DataProtection:KeysPath`
`/var/lib/harvest/keys`, the `keys` volume. `OperatorSubjectIds:0`, `Authority` and `ClientSecret` are typed per
environment; each organization binding is an owner key `Scfd:Console:OrganizationTenants:<organization id>`, since
the descriptor cannot name an organization. Switch `IsIdentityEnabled` on only after the issuer registers the client.

On dev the issuer is Ocharo's Identity, which registers clients from `ocharo-platform`'s descriptor. The console
there is client `harvest-console`, a code-flow client with permission namespace `harvest`. Its callback and sign-out
URIs are owner keys on `ocharo-dev`.

The image serves the console from `wwwroot` (`HostConfiguration.ServeConsole`, the be sdk's SPA hosting):

- files before routing and authentication;
- `index.html` for every other unmatched route, so a deep link such as `/sources/{id}/posts/{postId}` reloads;
- a JSON `404` for an unmatched `/api` or `/.well-known` route, never the page.

Hashed `/assets` files cache for a year; documents revalidate. A host without a built console answers `404` on page
routes.

The console's build writes a `.br` (Brotli 11) and a `.gz` (gzip 9) copy beside each text file over 1 KB, and the host
answers from the copy the caller takes, with the file's own headers
([precompressed files](../codebase/scfd.backend-services/to-extract/be/packages/Core/Web/Compression/precompressed-files.md)).
A file without a copy is compressed as it is served.

## Source profiles

`Scfd:Sources:Audience` picks what the host composes; each audience is its own deployment with its own PostgreSQL
database, API audience and operator credentials. Any other value fails `config check` and stops the boot; until it is
fixed, a verb runs on the `public` composition.

- `internal` (default; the dev SCFD): the named sources, provider settings and the Ocharo routes and verb.
- `public`: the generic engine and API only — no named source, provider setting or Ocharo route.
- A shared pool: the content packages a host loads supply the approved publishers and sources through its startup sync, and operators set section, cadence and run budgets; one collection
  pipeline per section serves any number of subscribing tenants, each with its own tenant holding
  `subscriptions:manage` and `events:read`; `filterKey: "tag:<tag>"` filters a subscription. Confirm bounded
  runs before enabling a pool's schedules.
- Sourcing is for internal use only, and every item credits its source by the external link (events-integration #50).

## Provisioning Ocharo on a target

`dotnet Scfd.Api.dll ocharo setup --publisher afisha [--selector [--selector-reset]] [--run]`
runs on the target's own settings through Wheelhouse Run, with no listener and no operator token.

- It creates or reuses tenant `ocharo` and one `wod.event.v1` subscription per reader channel of each selected publisher
  (filter `ocharo-fashion-v1`, context `catalog=ocharo-fashion`). Only Afisha's website is registered, and its pipelines come from
  its plan at startup. Repeating the verb keeps every existing row.
- Afisha's plan declares Russian Fashion and Exhibitions, and host startup writes their pipelines with the schedules off.
  Startup no longer creates a Concerts pipeline; one an earlier release created stays as stored.
- An operator's decisions win over the verb. A schedule an operator turned off stays off with `--schedules`, and a suspended or
  archived subscription is neither resumed nor replaced; stderr names both, and the JSON line carries them as
  `schedulesLeftOff` and `subscriptionStatus`. Turn such a schedule on with `pipelines schedule … --on`.
  - `pipelines schedule … --off` and a stage save that says off count as turned off even when the row was off already, so
    `--off` before the first `--schedules` keeps a planned row off.
  - `PUT api/pipelines/{id}` repeats every row, so it counts only for a row that was on. An off row it repeats, and a planned
    row nobody turned off, are turned on by `--schedules`.
- Schedules stay off unless `--schedules` is given; the flag turns on the capture and check rows of Afisha's planned
  pipelines (capture on the cron `0 1,7,13,19 * * *` in `Asia/Tashkent`, four windows a day, and a 24 h check).
- Setup takes no model option: a new source is declared `off` and an existing one keeps whatever mode it has, so setup
  never refuses a source an operator opened (a different robots posture still refuses). The mode is the source's
  declaration's (`engineering/development/ai-operations.md`); `sources processing --list` reads it
  (`ai-operations.md` § Reading the mode from the host).
- `--selector` also provisions Ocharo's one selector subscription, `ocharo-events` (schema `wod.event.v1`, context
  `catalog=ocharo-fashion`, live from now on), from the file the image ships, `ocharo-selector.json`: the type, domain,
  topic and timeframe clauses and `followRegistry: true`: the selector follows every registry publisher the instance
  provisions, in registry rank order, so a publisher joins by being provisioned and needs no file edit. The file's four
  `contentSources` entries (Afisha, ANONS, CAEx, Uzexpocentre) only give per-publisher context, such as the `defaultKind` of
  CAEx and Uzexpocentre; a listed publisher that is not provisioned is skipped. Setup binds each provisioned publisher
  to the content publisher whose `key` is its registry id and adds `contentPublisher` and `sourceName` to that ref's context, where
  the payload `context` carries them. Only `afisha` has a collector, so naming another
  publisher is refused. An instance with no registry publisher refuses with `No registry publisher is provisioned; run
  setup.`, after the channel rows are written. A file without `followRegistry` lists the publishers it follows, each
  needs provisioning first, and a missing one refuses with `Publisher {id} is not provisioned; run
  setup with --publisher {id}.`. Repeating the verb keeps the subscription as it is, a client's edits included;
  `--selector-reset` (only with `--selector`) puts the file's selector back as a selector change by `ocharo setup`, and
  a file equal to the stored selector keeps the version. The per-pipeline `ocharo-fashion-v1` subscriptions keep being
  created beside it until they retire.
- The selector switches no AI on. A target that extracts Ocharo's events names both of the file's domains in its settings:
  `Scfd__Processing__Extraction__Wanted__0__SubjectType` `event` with `__0__Domain` `style-fashion`, and
  `Scfd__Processing__Extraction__Wanted__2__SubjectType` `event` with `__2__Domain`
  `business-and-finance/industries/apparel-industry`. A new domain in the file, or in a tenant's own selector, needs its pair
  there too; `subscriptions preview` counts what is missing as `unextracted`.
- `--run` queues one bounded capture run per pipeline for the running worker. `--refresh` queues one refresh run per
  pipeline: the worker re-reads every known post, so a changed reader emits `post.changed` for each post whose
  projection changed.
- A run that is refused, or stored as failed as it is created, goes to stderr and the verb exits `1`; the last stdout
  line still prints, with `runs` listing what was queued.
- The last stdout line is one JSON object: `tenantId`, `subscriptions` (`contentPublisherId`, `channelId`,
  `pipelineId`, `subscriptionId`, `subscriptionStatus`, `schedulesLeftOff`), with `--selector` `selectorSubscriptionId`,
  `selectorVersion` and `selectorStatus`, and `runs`
  (`pipelineId`, `type`, `runId`); `runs` lists only runs this call queued. A consumer's `ClientGrantsJson` entry takes that `tenantId`.
  It also carries `skipped`, the publishers a bulk setup left out because the instance turned them off, and
  `isWorkerEnabled`; when the latter is `false` and the call queued a run, stderr adds `Scfd:Worker:Enabled is false
  on this target; the run waits for a worker.`
- With no `--publisher`, setup selects every registry publisher that has a collector.
- `--tenant <slug>` names the owning tenant, `ocharo` by default, and gives another tenant its own subscriptions;
  `ocharo setup --publisher afisha --tenant isolation-check` creates the empty second tenant whose subscription a
  consumer's token must not read (SCFD answers `404`).
- No Instagram channel type is registered, so `--instagram` adds no route, and `--instagram-hourly` or
  `--instagram-manual` with a `--publisher` is refused. `--instagram` with `--refresh` exits `2`.

`dotnet Scfd.Api.dll ocharo status [--publisher afisha]` writes nothing. Its last stdout line names the tenant
and, per channel, each schedule's cadence, next due time and latest run of its kind, for example
`afisha/fashion capture cron due 11-11T02:00Z last partial/page_limit 11-10T20:03Z; check 1d due …`; it exits `1`
when setup has not run for the tenant. Its `subscriptions` say whether Events still reads: per subscription that is not
archived, how many events wait and when it last pulled (`ocharo-events at least 1000 waiting, read 2026-12-29T10:00Z`).

The HTTP form, `POST /api/ocharo/content-sources/setup`, takes `{ shouldEnableSchedules, shouldIncludeInstagram, contentPublisherIds?,
shouldSetSelector, shouldResetSelector }` with the operator key or token: `engineering/architecture/contract.md` § Source host.

## Files service

Files holds public publisher logos (SVG, at most 128 KiB) and the private source media below. Startup sync checks
the stored logo hash for each declared publisher and uploads new, changed or confirmed missing logos. A missing
Files binding or a failed lookup stops startup, including a warm restart. Each of these startup calls gets at most
`Scfd:Assets:Files:SyncTimeout` (§ Settings), so a Files service that takes the connection and never answers stops the start after
that time, as a failure of the `Logos` stage. Set `Scfd:Assets:Files:BaseAddress`
and either a dedicated Files tenant key in
`Scfd:Assets:Files:ApiKey` or Files Identity client settings under `Scfd:Assets:Files:Identity`. The client needs
`files.read` and `files.write` in the Files tenant used for SCFD. Use a policy allowing raster images, ICO and SVG files
(Files kinds `Image`, which holds raster and ICO, and `Vector`, which holds SVG) up to 5 MiB with no orphan expiry and no default lifetime: a
logo is referenced only by its id in SCFD's table, so an orphan expiry would purge it and the logo would then not load.

| Where | Keys |
|---|---|
| Local compose | `.env`: `SCFD_FILES_URL` (required), `SCFD_FILES_KEY` (the tenant key, when the service asks for one) |
| Wheelhouse | `Scfd:Assets:Files:BaseAddress` (required), `Scfd:Assets:Files:ApiKey` (secret) |
| IDE run | `appsettings.Local.json`: `Scfd:Assets:Files:BaseAddress` and `Scfd:Assets:Files:ApiKey`, or `Scfd:Assets:Files:Identity` |

## Start a new store

The migration set starts a new schema and shares no file with the one of earlier releases. On a store they filled, each
`migrate` verb over the journal and each own verb that reads the store exits `1`, and a host stops at start, before any
write, with one line: `this version starts a new schema and needs an empty database`. Give the release an empty database,
and keep the old one until you no longer need it.

Without the old rows that is all: a `Development` start, or `migrate apply` on a target, makes the store, the first start
declares the packages' publishers and sources, and pipelines and subscriptions are provisioned as on any new target.

### Move the old rows

The old store must stand at `117`, the last file of the earlier set; run the last release that carried it once if it does
not. Stop every host of both databases and take a backup. Keep both databases on one server: the event feeds and the image
queue store the server's transaction numbers, which another server has not reached (§ Local Compose has the repair).

1. Set the two names, with the server and role in `PGHOST`, `PGUSER` and `PGPASSFILE`. The role owns both databases and may
   set `session_replication_role`: a superuser, or one with `GRANT SET ON PARAMETER session_replication_role`. An older
   `pg_dump` than the server refuses it; the database image has the right one.

   ```sh
   export OLD=scfd_old NEW=scfd_new
   createdb -T template0 -E UTF8 "$NEW"
   ```

2. Shared AI keeps its prompts, evals and inference log in the schema `ai`, a set of its own that did not change. Copy it
   whole before the first `migrate apply`; skip this when the old database has no such schema.

   ```sh
   pg_dump -n ai "$OLD" | psql -q -v ON_ERROR_STOP=1 -d "$NEW"
   ```

3. With the service's settings and `DB_CONNECTION` at the new database, make the schema: `dotnet Scfd.Api.dll migrate apply`.
4. Copy the tables with `bash`. It takes the tables and columns both schemas have: a dropped one stays behind, a new column
   starts empty, and a new table keeps the rows its migration wrote, such as the taxonomy's Russian and Uzbek labels.
   `replica` keeps triggers and foreign keys quiet, since every row arrives as the old store had it.

   <!-- move-rows -->
   ```bash
   set -euo pipefail
   old() { psql -X -v ON_ERROR_STOP=1 -d "$OLD" -Atc "$1"; }
   new() { PGOPTIONS='-c session_replication_role=replica' psql -X -q -v ON_ERROR_STOP=1 -d "$NEW" -Atc "$1"; }
   listed="SELECT string_agg(relname, ',') FROM pg_class WHERE relnamespace = 'scfd'::regnamespace AND relkind IN ('r', 'p') AND NOT relispartition"
   tables=$(new "SELECT unnest('{$(new "$listed")}'::text[]) INTERSECT SELECT unnest('{$(old "$listed")}'::text[]) ORDER BY 1")
   had() { old "SELECT string_agg(attname, ',') FROM pg_attribute WHERE attrelid = '$1'::regclass AND attnum > 0 AND NOT attisdropped"; }
   columns() { new "SELECT string_agg(quote_ident(attname), ', ' ORDER BY attnum) FROM pg_attribute WHERE attrelid = '$1'::regclass AND attnum > 0 AND NOT attisdropped AND attgenerated = '' AND attname = ANY('{$(had "$1")}')"; }

   # The migrations' own rows go first: the old store may hold an operator's change to them.
   new "$(printf 'DELETE FROM scfd.%s;\n' $tables)"
   # A month's partition must stand before its first capture.
   for month in $(old "SELECT DISTINCT to_char(captured_at AT TIME ZONE 'UTC', 'YYYY-MM-01') FROM scfd.captures"); do
     new "SELECT scfd.ensure_capture_partitions(0, '$month 00:00Z')" > /dev/null
   done
   for t in $tables; do
     list=$(columns "scfd.$t")
     old "COPY (SELECT $list FROM scfd.$t) TO STDOUT" | new "COPY scfd.$t ($list) FROM STDIN"
   done
   for t in subscription_event subject_events; do
     old "SELECT format('SELECT setval(%L, %s, %L)', '$(new "SELECT pg_get_serial_sequence('scfd.$t', 'id')")', last_value, is_called) FROM $(old "SELECT pg_get_serial_sequence('scfd.$t', 'id')")" | psql -X -q -v ON_ERROR_STOP=1 -d "$NEW" > /dev/null
   done
   new "ANALYZE $(printf 'scfd.%s\n' $tables | paste -sd, -)"

   # Every copied table, those of step 2 too: rows and md5 on both sides.
   for t in $(printf 'scfd.%s\n' $tables) $(old "SELECT 'ai.' || relname FROM pg_class WHERE relnamespace = to_regnamespace('ai') AND relkind = 'r' ORDER BY 1"); do
     check="SELECT count(*) || ' ' || coalesce(md5(string_agg(md5(r::text), '' ORDER BY md5(r::text))), '-') FROM (SELECT $(columns "$t") FROM $t) r"
     a=$(old "$check"); b=$(new "$check")
     [ "$a" = "$b" ] && echo "same $t $a" || echo "DIFFERENT $t: old $a, new $b"
   done
   ```

5. Go on only when every line says `same`. Run `migrate check`, then start one host with `Scfd:Worker:Enabled=false` and check
   `/health`, sources, schedules and subscriptions before workers and traffic return.

What stays behind: the columns and tables the new schema no longer has (nothing read them), the journals old rollbacks
used, and sign-in sessions, so people sign in again. Files keeps its files; the rows still name them.

## Private source media

The internal host queues icons for registered web sources with pipelines and copies HTTPS images from newly collected
posts, as any host of the module does that adds the worker (`packages/Module/Media/media.md`); the source media worker runs only while `Scfd:Worker:Enabled` is true, and only for sources whose package this
host loaded. Images already copied stay readable without the package. Eligible images are on the source's own host or on the image domains its adapter declares
(`AdapterDescriptor.Media`; OLX declares `olxcdn.com`, first 6 images of a post), a declared domain and its subdomains
only, with the default port and no credentials in the URL. Requests use SCFD's robots policy and host pacing, and a
declared domain's images keep the adapter's gap per image host. An image waits in the queue until its host's next start
is near enough for a fetch to wait for, so a slow image host holds back no other. SCFD serves the stored bytes through the source's
authorized API and uses the source URL while an image copy is pending or unavailable.

Operators choose which WebP sizes to generate under **System → Media**. New instances enable all five presets
(`s1` through `s5`) for post photos and posters. The saved selection is instance-wide and applies to future copies. The existing worker
copies one asset at a time per SCFD instance, including its selected variants. Files keeps original bytes for every
copy. Source icons request an empty preset list. SCFD cards ask for `s3` and the detail viewer reads the original.
Subscribers can request the same preset through Files using the delivered file reference.

Each minute a pass looks for images that have no job yet. A host's first pass reads every post of its sources; the ones after it read
only the posts and links changed since, by the transaction that last changed them (`images_tx`). A pass starts
from the oldest transaction still open at the one before, so a change that commits late is read too. A source is read whole
again when it is resumed or its package loads, when its host, its declared domains, its image limit or the cutoff changes, and
after the database server restarts or a restored copy takes the store's place, since a restored store counts its transactions
anew or lacks jobs of older ones. A pass queues up to 500 images and leaves the rest to the next. A job deleted by hand
comes back at the next whole read.

The collection cutoff is the time on SCFD's clock when a new store's first host with the worker on started. Older posts with
missing copies are deferred to the backlogged manual refresh.

The copier records each attempt on the job: `outcome` and `finished_at` for every attempt,
and `bytes`, the bytes uploaded to Files, for a copy. The outcome is one of `copied`; `rejected` (the URL does not parse or
the destination policy refuses it); `fetch_<outcome>` (the fetch did not return `Ok`: `fetch_gone`,
`fetch_robots_disallowed`, `fetch_rate_limited` and so on); `redirected_off_policy` (the final URL fails the policy);
`unsupported_type`, `empty` and `too_large` (the content checks); and `files_declined` (Files refused the upload; the job
retries in 15 minutes).

Media rules:

- Declared image hosts come from the adapter run planning picks (the one bound to the source), read
  through the registry broker, so no schema holds the declaration; the answer is kept for one queue scan interval, so a
  scan, the claims after it and their copies share one registry read.
- A web source's images queue from its own host and from the declared domains, up to its declared limit of images per
  post, else `PostMediaCopyConstants.MaxImagesPerPost`; image copies follow whether a source linking the post is on (a post whose
  every linking source is off stays queued and unclaimed); favicons follow the source's catalog on/off state.
- A source's own host comes from its URL, lower case, without userinfo or port; a web source's favicon is read from that
  host's root. A declared domain counts only as a dotted host name, in lower case, and matches only a plain https
  authority (letters, digits, dots and hyphens), so a URL with userinfo or an explicit port never reads as a host.
- The destination policy admits a declared domain's own host and every subdomain, never a look-alike such as
  `evilolxcdn.com` or `olxcdn.com.evil.test`; the guarded fetcher still checks public IPs, redirects and host pacing, and
  web images obey robots rules.
- An image from a declared domain paces that host by the adapter's gap; the source's own host keeps its pacing.
- Official Instagram media URLs deliver signed API artifacts, not website documents to crawl, so only those image jobs
  omit robots discovery; Meta CDN destination, public-IP, redirect, host pacing and response guards stay active. Web
  images, including those from a declared image domain, and favicons keep the default robots checks.
- A claim first lists the sources it may copy for now: active, with a host that is neither paused nor waited for. With
  none it reads no job; with some it passes the jobs of the others inside `ix_source_assets_pending`, without their rows.
- A claim takes the next due job and defers its retry by fifteen minutes, so one worker holds it; it checks the job's
  image is still within its post's limit. The post the image was queued for (`post_id`) answers first; only when that one
  no longer wants it does the claim look the image up in the other posts that show it. It checks the longest due jobs one
  by one, twenty at most, up to the first that is wanted, and puts each image before it that no post wants now off by an
  hour, so an image whose source is turned on again is copied within the hour. Finishing an attempt records why the copy
  waits, the retry time, the outcome, the finish time and, for a copy, the bytes; the first check that fails names the
  outcome, in the order the checks run.
- The retry wait after a fetch that ended without an image (`Ok`, `Gone` or `RobotsDisallowed`) is one day; after a fetch
  that failed with no retry time, one hour; after a URL the destination policy refuses, seven days.

`dotnet Scfd.Api.dll assets report [--sources <id,id>]` reads those records through Wheelhouse Run, with no
database access, listener or operator token. It reads in one read-only, repeatable-read transaction, writes nothing,
prints one JSON line and exits `0` (`1` the store could not be
read, `2` usage). It prints counts only, never an origin URL, file id, contact value or post text; an error names the failing
argument. The line holds:

- `generatedAt`, `contentSources` and `totals`; `--sources` limits the output to the named sources. A source is listed when it is
  active and has any asset job or any linked post.
- per source `contentSourceId`, `key` and `type`, then `images`: `jobs`, `copied`, `due` (not copied, retry time reached),
  `deferred` (not copied, retry later) and `byOutcome` (a count per outcome, `unrecorded` for a job not tried yet);
  `bytes` over the copied images: `sized`, `unsized` and, over the sized ones, `total`, `min`, `median` (the lower middle
  value of an even count) and `max`, all `null` when none is sized; `favicon.isCopied` (`true`, `false`, or `null` with no
  job); and `posts` over linked posts that are live (not merged, not `gone`, link not retired): `total`, `withContact`,
  `withPhone` and `withEmail`, read from the `type` of each item of the post's `contacts`.
- `totals`: `contentSources`, `images`, `bytes` and `posts` over the listed sources, a post linked to several of them counted once.

A result line over 16 KiB is cut by Wheelhouse; the verb says so on stderr, and `--sources` names fewer sources.

## Provisioning Haven on a target

`dotnet Scfd.Api.dll marketplace setup --profile haven [--schedules] [--run] [--issue-key]` applies the
`haven` marketplace profile on the target's own settings through Wheelhouse Run, with no listener and no operator token.
A profile is data (`sources/Module/Marketplace/MarketplaceProfiles.cs`); another product adds a profile, not a verb.

- It creates or reuses tenant `haven` and one subscription per saved search of a registered site: OLX's Tashkent
  apartments and houses for long-term rent and Tashkent daily rent. OLX's pipelines, those three among them, come from
  its plan at startup, with their limits and cadence.
  Each pipeline gets one `wod.post.v1` subscription
  with filter `marketplace-listing-v1` (listings only) and context `catalog=haven-rent-res`, `search=<key>`. Repeating
  the verb keeps every existing row.
- `--schedules` enables capture every 2 h and the daily link check, keeping tuned intervals and leaving off what an
  operator turned off, as `ocharo setup` does. A suspended or archived subscription stays as it is.
  A run reads at most 60 ads over at most 50 catalog pages.
- Setup takes no model option, as `ocharo setup` does: a new source is declared `off` and
  an existing one keeps its mode. `auto` lets the AI passes run on every write, `manual` only on a
  named run (`extract run --post`, `processing`), `off` never (`ai-operations.md`). The HTTP form takes no model option either.
- AI results for Haven (`development/extraction.md`, `architecture/contract.md` § Listing delivery): set the host's
  `Scfd__Processing__Ai__Enabled`, the provider key, `Scfd__Processing__Tags__Enabled` and Haven's wanted pair beside
  Ocharo's, `Scfd__Processing__Extraction__Wanted__1__SubjectType` `listing` and `Scfd__Processing__Extraction__Wanted__1__Domain`
  `real-estate` (`deploy.yml` declares `:1`; `:0` and `:2` are Ocharo's, § Provisioning Ocharo on a target), register the listing prompt with
  `extract prompt --use-case listing --file …`, with the OLX source declared `auto`. The three
  OLX searches skip `post-tags`: their sections imply `listing` and `real-estate/apartments`,
  `real-estate/houses` and `real-estate/real-estate-renting-and-leasing`, which the write stores in code (tier `Rules`), and `extract-listing` queues on
  the write, on Haiku by the default `Extraction:Models:0`. Each done
  answer reaches the search's subscription as `post.extracted` with `base.extras.listingAi`; a failed one reaches nothing. Haven's
  key keeps `events:read`. An OLX ad stored before this takes its section tags on its next write (a changed capture, a
  state change) or when `post-tags backfill` queues it, which tags it in code, not with a model call; that raises the post's
  revision, but Haven's subscription is sent no `post.changed` for a revision that only moved the tags (the
  `marketplace-listing-v1` filter withholds it), while a changed title, text, price or state is; `extract backfill` then
  queues what has tags and no answer.
- AI spend: `Scfd__Processing__Budget__LimitUsd` (with `SoftShare`, `CycleStartDay`, `SinceUtc`; `deploy.yml` declares
  them) caps the AI cost of this target so one credit is not overrun; `processing budget` reads it
  (`development/ai-operations.md` § Spend guard).
- `--run` queues one bounded capture per active collection pipeline. A run that is refused, or
  stored as failed as it is created, goes to stderr and the verb exits `1`; the last stdout line still prints, an issued
  key's secret included.
- Haven's credential is a tenant API key named `haven-supply` with `events:read` only, sent as `X-Api-Key`.
  `--issue-key` issues it when the tenant holds no active one; `--rotate-key` revokes the active ones and issues a new
  one. The secret appears once, in the last stdout line, never on stderr; move it into Haven's target setting without
  printing it. Picked over an OAuth client: an OAuth client needs a release of the issuer's Identity (Ocharo's on dev)
  and a `ClientGrantsJson` redeploy here, and production has no SCFD issuer yet.
- The last stdout line is one JSON object: `profile`, `tenantId`, `searches` (`key`, `url`, `contentSourceId`,
  `pipelineId`, `subscriptionId`, `subscriptionStatus`, `schedulesLeftOff`, `isImportOnly`, `canCapture`), `consumerKey` (`id`, `prefix`, `secret` only when issued), `runs`
  and `isWorkerEnabled`, with the same stderr line as `ocharo setup` when the worker is off and a run was queued. It also carries `skipped`: a
  site the instance turned off is skipped and its key (`marketplace.olx_uz`) listed there, and stderr names
  `sources catalog on {key}` to turn it on.
- Haven Supply reads one subscription per search, each with its own cursor; a pull page is
  `{ data: { data, next, hasMore } }` and each listing link carries `captureId`, `externalKey`, `capturedAtUtc` and
  `sourceFields` with schema `olx.ad.v1`. A post Haven already received also reaches it as `link.state` (`suspect`,
  `gone`, `relisted`) and as merges. The searches of one site share its source, and check runs pick due links
  source-wide, so a lifecycle event can arrive on a sibling search's subscription too: apply it by `externalKey`,
  idempotently (rehearsed locally on 2026-11-14 with two direct 404s: `suspect`, then `gone`, on all three).

`dotnet Scfd.Api.dll marketplace status --profile haven` writes nothing; its last stdout line gives the active
key count and, per search, each schedule's cadence, next due time, latest run and the events its subscription's first
pull page holds (`events 5`, `events 100+`), so the deployed host proves delivery with no consumer key. The look does not
count as Haven's read; `subscriptions list --tenant haven` says when Haven last read and what waits.

Through Wheelhouse Run, the job record never holds the issued secret: the runner cuts token-like runs out of the last
line and keeps that line for the owner to read once, within 15 minutes, beside the job. Issue the key when Haven's
target is ready to take it.

The HTTP form, `POST /api/marketplace/haven/setup` with `{ shouldEnableSchedules, shouldIssueKey, shouldRotateKey }`, and
`GET /api/marketplace/profiles` / `GET /api/marketplace/haven/status` take the operator key or token.

`POST /api/marketplace/haven/searches/{search}/listings` imports authorized rentals for `birbir-apartments-rent` and
`domtut-apartments-rent` with the operator credential, given the original `externalId`, listing `url` and `title`
([marketplace contract](../architecture/contract.md#marketplace-sources)). Those sites are not registered, so on a fresh
target setup makes no import pipeline and the route answers `404`.

Haven's OLX searches on harvest-prod run at a 15 s host pace. That host has no operator route, so the `pipelines` host verb
does the operator's pace, run, cancel, pause and schedule steps through Wheelhouse Run with no operator token. Each form
prints one JSON object as its last stdout line and exits `0` done, `1` refused, not found or a store error, `2` usage; the
pipeline ids are the setup output's `searches[].pipelineId`.

- `pipelines pace --source olx_uz_website --ms 15000` sets the least gap between two requests to the source's
  host, 1000–60000 ms. Every source on that host shares it, so the pace is the host's, not Haven's alone. A slow pace costs
  time only: while the next start is more than half of `Scfd:Fetch:Timeout` away, the host's items stay queued. A page that
  redirects needs its second start within the timeout, so at a pace of the whole timeout (60 s) it fails and is parked.
- `pipelines run --pipeline <id> [--kind capture|check|refresh|post_preview_capture|post_follow_up_capture]` queues one run (capture by default) and is
  refused while a run of that kind is queued or running. `sweep` is a usage error. The last line is
  `{"pipelineId","runId","type","status","isWorkerEnabled"}`; on a target whose `Scfd:Worker:Enabled` is false the run is still
  queued, `isWorkerEnabled` is `false` and stderr adds `Scfd:Worker:Enabled is false on this target; the run waits for a worker.`
- `pipelines cancel --run <id>` cancels a queued, running or paused run and fences its outstanding work; the last line is
  `{"runId","pipelineId","type","status","previousStatus"}`. A finished or unknown run, or one that finishes before the cancel
  lands, exits `1`.
- `pipelines pause --pipeline <id>` pauses a pipeline as the operator; `pipelines resume --pipeline <id>` resumes one the operator
  paused. A pipeline paused for another reason, or a resume while its source is off, exits `1`. The last line is
  `{"pipelineId","status","pauseReasonType"}`.
- `pipelines active` writes nothing and lists every queued, running and paused run, oldest first:
  `{"runs":[{"runId","pipelineId","type","status","triggerType","queuedAtUtc","startedAtUtc","age"}]}`, `age` since it was
  queued; stderr has one line per run.
- `pipelines hosts` writes nothing and lists each host lane the work uses, with the lane's pause
  and its host's:
  `{"hosts":[{"host","lane","isPaused","pausedUntilUtc","consecutiveFailures","lastChallengeType","hostPausedUntilUtc","retryAfterUntilUtc","pauseReasonType","queued","running"}]}`.
  `pausedUntilUtc` is the lane's pause (`host_lane`); `hostPausedUntilUtc` with its `pauseReasonType`, and `retryAfterUntilUtc`,
  are the host's (`host_state`), which the engine's claim honours too. `isPaused` is true while the lane's pause is in the
  future, or the host's pause or Retry-After is and the lane holds work of a run kind they hold: the engine's claim skips
  the host's two for Post Content Processing runs only, judged by the run's kind, not the lane's name. So a lane whose work
  is all Post Content Processing (the `process` lane those runs use) counts only its own `pausedUntilUtc`, in `isPaused` and
  in the stderr count, and its row still shows the host fields; a capture item in a policy lane that is also named
  `process` counts the host's pause. Stderr names each pause, why and when it lifts. A lane resumes once all three have
  passed, a Post Content Processing lane once its own pause has, or at once after `unpause-host`.
- `pipelines unpause-host <host> [--lane <lane>]` lifts a host's pause as the operator, taking the host's fetch lock
  first, then the scheduler lock: it clears `host_lane.paused_until` and `consecutive_failures` on every lane of the host
  (or on the one `--lane` names) and the host's `host_state` pause, Retry-After and reason; a lane's `lastChallengeType`
  stays as the record of the refusal, and
  the next refusal backs off from the first step again. The host is spelled as `pipelines hosts` prints it. The last line
  is `{"host","lane","wasPaused","before":{"lanes":[{"lane","pausedUntilUtc","consecutiveFailures","lastChallengeType"}],"hostPausedUntilUtc","retryAfterUntilUtc","pauseReasonType"},"cleared"}`:
  `before` holds the old values (`pauseReasonType` as the fetch outcome's camelCase wire value, as `pipelines hosts` prints it) and `cleared` names each value the write changed (`<lane>.pausedUntilUtc`,
  `<lane>.consecutiveFailures`, `hostPausedUntilUtc`, `retryAfterUntilUtc`, `pauseReasonType`); stderr has one line per
  cleared pause and ends `pause lifted on …; the next claim may proceed`. A host with no pause in force exits `0` with
  `wasPaused` false and `nothing to lift`; a host the engine has planned no work for, or a lane the host lacks, exits `1`.
  An item a rate limit deferred keeps its own `not_before`, so it waits that out.
- The `pipelines` verbs read the one shared pool and take no `--tenant`; `pace --source` names a source by id or key.
- `pipelines schedule --pipeline <id> --kind capture|check|refresh|post_preview_capture|post_follow_up_capture
  (--every <d> | --cron '<expr>' [--tz <zone>]) [--off|--on] [--walk full|new|resume] [--batch <1-500>] [--gap-ms <0-60000|host>]
  [--parallel <1-16>]` sets that kind's schedule; the other schedules, the name, the scope and the limits stay, and a pipeline
  with no row of that kind gets one.
  - `--every` makes it an interval row (`15s`, `15m`, `1h`, `2h30m` or `01:00:00`; at least 5 minutes, and for Post FollowUp
    Capture at least 15 seconds). `--cron` makes it a cron row (five fields, or six with seconds) in `--tz`, an IANA zone the
    host knows, else in the row's stored zone (`Asia/Tashkent` for a new row); `--tz` needs `--cron`. Either one leaves the row
    on unless `--off` is given.
  - `--off` or `--on` alone switches the stored row and keeps its mode, cron, zone, interval and window, so an Ocharo cron
    capture turns off and back on unchanged; a kind with no row then exits `1`.
  - A row this verb leaves off is recorded as turned off by an operator, also one that was off already: a setup with
    `--schedules` and the startup stage seeds leave it off until an operator turns it on.
  - `--every` with `--cron`, `--off` with `--on`, or a cron or zone that does not parse is a usage error (exit `2`).
  - The last line is `{"pipelineId","schedules":[{"type","modeType","every","cron","timeZone","isEnabled","nextDueAtUtc","stage"}]}`.
  - A `post_preview_capture` or `post_follow_up_capture` row is a stage row, saved as `PUT api/pipelines/{id}/stages` saves it;
    enabling one while the pipeline has an enabled capture schedule is refused with exit `1`, and the message names the command
    to run first (`pipelines schedule --pipeline <id> --kind capture --off`).
  - Turning a row on that was off clears the pipeline's automatic turn-off and starts its failed-run count again, and the
    report line says so.
  - The stage flags tune the stage row, and an omitted flag keeps the stored value: `--walk` (Post Preview Capture only) is `full` to read
    the whole catalog on every run, `new` to read from the first page until a page saves nothing new, or `resume` (the
    default) to continue at the cursor; `--batch` (Post FollowUp Capture only) is the items a run takes, 1–500; `--parallel` (Post FollowUp Capture only)
    is how many it fetches at once, 1–16; `--gap-ms` (Post Preview Capture and Post FollowUp Capture) is the gap between the starts of the stage's own
    requests to its host, 0–60000 ms, and `host` clears it so the host's pace applies again. A flag on another kind, a
    repeated flag or a value that is not a number is a usage error (exit `2`); a number out of range is refused with exit `1`
    and nothing saved. Each stage row (Post Preview Capture, Post FollowUp Capture, Post Content Processing) prints a `stage` object
    `{"batch","walkType","gapMs","parallel","isDisabled"}` in this form and in `show`, with `"resume"`, `"host"` and `1` for the
    unset values.
  - Only an operator sets `--gap-ms` and `--parallel`, as only an operator sets the host pace: the verb runs as the host's
    operator, and a tenant key that sends `gapMs` or `parallel` to `PUT api/pipelines/{id}/stages` (or sets them on a pipeline
    it declares or updates) gets 403 and nothing is saved. A tenant save that keeps the stored values passes.
  - A stage's own gap replaces the host's pace (`pipelines pace`), the reader's declared gap and the 2 s fetch minimum for
    that stage's requests, so a host pace under 2000 ms still behaves as 2000 ms for every request that has no gap of its own;
    `--gap-ms` is the way to go under it. What still binds a request that has its own gap: the host's `robots.txt`
    `Crawl-delay` (as stated, up to one day), a `Retry-After`, a pause after a challenge, block or rate limit (for every pipeline on the host), and a
    delay a refusal raised above the minimum. A refusal stops the run and pauses the host, and a reply still in flight does not
    lift that pause.
- `pipelines auto-off --pipeline <id> --after <0-1000|default>` sets how many failed runs in a row turn this pipeline's
  schedules off: `0` never, `default` the host's value. It writes only that value; it never turns a row on or off and never
  starts the count again. Exit `2` for a missing or out-of-range `--after` or any other flag.
- `pipelines show --pipeline <id> [--runs <n>]` writes nothing; it reads the pipeline's name, status, limits and schedules, the
  Post Preview Capture and Post FollowUp Capture stage rows among them, its `autoOff` (`after`, `isFromDefault`, the `failures` in a row so far and `off`,
  null or the turn-off's `atUtc`, `runId`, `failures` and `reasonType`), and its newest runs' counters, with no post text and no URL. Each run row has `bytes`, the metered wire bytes (gzip/br as
  received) since v0.2.67 and the decoded bytes for a run before it; `last24h` (`since`, `runs`, `requests`, `bytes` and `byType`
  with the same three sums per work type) totals the pipeline's runs that started, or never started and were queued, in the last 24
  hours, so the OLX IP server's per-GB bill reads without the SCFD console.

A capture run restarts at catalog page 1 and re-reads the newest ads, so a source with a large catalog
is walked with the Post Preview Capture and Post FollowUp Capture pair instead: Post Preview Capture lists the catalog's pages into the saved previews (from its
cursor, or from the first page with `--walk full` or `--walk new`), and Post FollowUp Capture captures the pending ones in batches (§ Source
stages). Capture off, the whole catalog listed every 5 minutes, 50 ads collected every 15 seconds, 250 ms apart, 4 at once:

```
pipelines schedule --pipeline <id> --kind capture --every 6h --off
pipelines schedule --pipeline <id> --kind post_preview_capture --every 5m --walk full
pipelines schedule --pipeline <id> --kind post_follow_up_capture --every 15s --batch 50 --gap-ms 250 --parallel 4
```

Add `--gap-ms` to the Post Preview Capture line when the walk should not slow the Post FollowUp Capture. A walk that takes longer than its interval runs
back to back: a slot that finds the pipeline's Post Preview Capture run still active queues nothing and passes, so the next run starts at
the first slot after the walk ends. `--walk new` reads only the newest pages (it stops at the first page that holds nothing
new), which costs about a page or two per run when little is new.

`pipelines run --pipeline <id> --kind post_preview_capture` and `--kind post_follow_up_capture` start either stage at once, before its first due time.

A pipeline stays as it is while its runs fail: each blocked run is data, so nothing stops a source that refuses us. Only a long
streak does, and only by itself. When 10 capture, check, refresh, Post Preview Capture or Post FollowUp Capture runs in a row have failed, the pipeline's
schedules of those five kinds turn off (`isEnabled` false, no next due time) and the turn-off is logged and recorded with the time,
the run that reached the count and what it ended on (`pipelines show`'s `autoOff`; the console's Pipelines pages). A run fails
when a step of it failed and it saved nothing (a check or a refresh: read nothing; an ad found gone is nothing saved): a block,
a challenge, a waiting room, a rate limit, a login or robots refusal, a network error, a limit reached with every step failing,
or a queue-time failure. A run that captured anything, `partial` included, a Post Preview Capture run that saved previews, a
Post FollowUp Capture run that only found ads gone and any other `completed` run start the count again; a `completed`
`no_items` run, a cancelled run and a run with nothing saved and no failed step (a page limit) neither
count nor reset. Post Content Processing schedules, the pipeline's state and runs started by hand stay as they are. To turn a row back on, use
`pipelines schedule … --on` (or `--every <d>`), the console, `PUT api/pipelines/{id}` or `PUT api/pipelines/{id}/stages`: it clears the record
and starts the count again, and runs queued before it never count. `ocharo setup` and `marketplace setup` with `--schedules`,
and the startup stage seeds, leave a turned-off pipeline as it is. Both also leave off a single row an operator turned off.

The host's value is `Scfd:Worker:AutoOffAfter` (`Scfd__Worker__AutoOffAfter`, 0–1000, default `10`; `0` never turns any
pipeline off), and a pipeline's own `pipelines auto-off` value wins.

`assets report [--sources <id,id>]` is the read-only form for a source's image copies: copies by state, outcome and bytes, and
live posts by contact kind, as counts only (§ Private source media).

## Integrations

Every provider integration ships in the image and stays inactive until configured. `Scfd:Integrations:Enabled`
and `Scfd:Integrations:Captcha:Enabled` default to `false`. A configured route stays fixed for its source
origin; rotating proxy pools to get past a site's limits stay out (events-integration #50, #63).
Provider setup and protocols: [integration-providers.md](../research/integration-providers.md).

- OLX egress: enable `Scfd:Integrations:Enabled` and set `Scfd:Integrations:OlxProxyProfile` to a profile name in
  the vault setting `Scfd:Integrations:ProxyProfilesJson`, which holds that profile's proxy URI and credentials.
  The route covers `https://olx.uz` and `https://www.olx.uz`. Choose either a profile or the inline
  `Scfd:Integrations:OlxProxy:{Server,Username,Password}`; recreate the service to apply a profile change.
  [Provider comparison](../research/olx-egress-options.md)
  - Every OLX fetch asks for `gzip` and `br`; `scfd.runs.bytes`, `MaxBytes` and `scfd.resource_usage` count the wire bytes the IP
    server bills, while the 5 MiB response limit stays on the decoded page.
  - The route reads `robots.txt` once per host and day, not once per fetch, and keeps its proxy connections for the process.
- CAPTCHA: `deploy.yml` declares no CAPTCHA key; configuring it on a target requires declaring its credential keys.
- Instagram: the host composes no collector, so `deploy.yml` and Compose declare no `Scfd:Instagram` setting. A host that
  composes it needs a connection plus declared, unpaused publisher pipelines ([Instagram](instagram.md)).

## Wheelhouse

- Point the target at an empty database before the first rollout of this schema: [Start a new store](#start-a-new-store).
- `Dockerfile` builds the console in a Node stage (`vite build` of fe-scfd, then of `@scfd/web`) into the
  image's `wwwroot`, and publishes `service/Scfd.Api` from `engineering/codebase`. The image is
  built through shared pipelines `v0.18.0` (`publish-docker-image.yml`), whose CI runs the whole solution's tests and
  builds the release bundle. Wheelhouse v0.12+ runs migration, configuration check, rollout and verification.
- The descriptor exposes `/` and `/api` on the `app` site, and a change under `scfd.frontend-services` rebuilds the
  image. The service health probe calls `/health` over the platform network.
- Target settings in `/app/appsettings.Target.json` include `DatabaseSettings:ConnectionString`, the service access
  settings above, `Scfd:Sources:Audience`, the integration keys and ingress trust via `Deployment:TrustedProxies` or
  `Deployment:TrustedNetworks`.
- PostgreSQL 19 or newer, with UTF-8 and `pg_trgm`: a host refuses an older server at start, but the `migrate` verb
  does not check the version. `dotnet Scfd.Api.dll migrate sets --json` lists the `scfd` set. `migrate check` verifies
  schema compatibility with the image. Local boot applies migrations. Deployed boot checks the schema level. SCFD's own
  connections put no time limit on a migration; give a `Migrations:ConnectionString` override `Command Timeout=0`.
- `dotnet Scfd.Api.dll config check` validates target settings, service access and source options included.
  The dev probe checks `/health` and `/api/system/status` with `Host: localhost`; the status response reports the image
  version and source revision.
- Moving the dev SCFD from the former `harvestadapters` product to `harvest` keeps its database and Events'
  subscription IDs (events-integration #63). Provision subscriptions before enabling consumer jobs, and confirm bounded runs
  and tenant isolation on dev before enabling schedules.

### Source stages

Each registered section has independent Post Preview Capture, Post FollowUp Capture, and Post Content Processing schedules.
Batch size bounds Post FollowUp Capture detail captures (1–500) and Post Content Processing saved captures (1–2000). Post Preview Capture ignores `BatchSize` and follows
the declared catalog and run budgets.

- **Walk** (`WalkType` on a Post Preview Capture stage): `Resume`, the default, continues at the saved cursor and keeps the pipeline's request
  budget. `Full` clears the cursor and lists the whole catalog from its first page on every run, saving only the ads it does
  not hold yet (a known ad stays captured); `New` clears the cursor too but stops paging at the first catalog page that saves
  no new ad, so a newest-first catalog costs about a page or two per run when little is new. A `Full` or `New` walk is not cut
  by the pipeline's request budget: a run of it ends `exhausted` at the catalog's last page (or `New`'s first known page), and
  only its byte and time budgets (and the engine's own request ceiling) still end it early.
- **Post FollowUp Capture budget**: a run takes up to its `BatchSize` pending items and its request budget does not cut it, so a batch of
  100 under a pipeline `MaxRequests` of 70 captures 100. A scheduled Post FollowUp Capture slot with nothing pending queues no run (the next
  due time still moves on), which keeps a 15-second schedule from filling the run history; a run started by hand with nothing
  pending still records `no_items`.
- **Interval**: a Post FollowUp Capture schedule may run as often as every 15 seconds (`00:00:15`); every other schedule stays at 5 minutes or
  more.
- **Gap and parallel fetches** (`GapMs` 0–60000 ms and `Parallel` 1–16 on a Post FollowUp Capture stage; `GapMs` also on Post Preview Capture): the
  gap between the starts of the stage's own requests to its host replaces the host pace, the reader's gap and the 2 s fetch
  minimum, and a Post FollowUp Capture stage with `Parallel` above 1 fetches that many items at once. The host's `Crawl-delay`, `Retry-After`,
  pauses and refusal delays still bind, and only an operator may set either (a tenant key gets 403). A run that sets neither
  paces and claims as before.
- **Claim pools**: `Scfd:Worker:ParallelSlots` (default 16, 1–64) is how many claims of parallel runs a worker executes at
  once, beside its one slot for every other run; a parallel run never holds more items than its `Parallel`.
The console's Pipelines tab controls automatic scheduling and manual runs.
Choose scheduled Capture or scheduled Post Preview Capture and Post FollowUp Capture per section. Check and Post Content Processing can run with either path.

An instance can seed missing stage settings under `Scfd:PipelineStages` in its mounted
`appsettings.Target.json`. Select a section by `PipelineId` or by its `Source` (the source's key) and section URL.
Existing stage settings take precedence over the seed on restart, and a stage an operator turned off stays as stored,
settings and all, whatever the seed says. `WalkType` is `Resume`, `Full` or `New`.

```json
{
  "Scfd": {
    "PipelineStages": [{
      "Source": "olx_uz_website",
      "SectionUrl": "https://www.olx.uz/nedvizhimost/kvartiry/arenda-dolgosrochnaya/tashkent/",
      "Schedules": [
        { "Type": "PostPreviewCapture", "ModeType": "Interval", "Every": "02:00:00", "IsEnabled": false, "Stage": { "WalkType": "New" } },
        { "Type": "PostFollowUpCapture", "ModeType": "Interval", "Every": "00:10:00", "IsEnabled": false, "Stage": { "BatchSize": 20, "GapMs": 5000, "Parallel": 1 } },
        { "Type": "PostContentProcessing", "ModeType": "Manual", "IsEnabled": false, "Stage": { "BatchSize": 20 } }
      ]
    }]
  }
}
```

Post Content Processing uses saved readings. Its `Processor` defaults to `saved-reading@1`, which takes no model. For rental terms,
select `rental-terms@1`, set `Model` to a registered route and open the source to models (its declaration's mode `auto`; `manual` allows Post Content Processing runs started by hand only). Configure `Scfd:Processing:OpenAi:Models` with model IDs and
provide `Scfd__Processing__OpenAi__ApiKey` through the environment or secret store. A model processor's results are
stored under `{processor}:{model}`; a model without a model processor is refused.
Stages can filter saved captures by title and publication time.

## Operations

Run operator verbs through Wheelhouse Run as `dotnet Scfd.Api.dll <verb> …` with the target's settings, no listener
and no operator token. Most verbs write one JSON object on the last stdout line; `sources processing --list` writes
text. The built-in `migrate` and `config` write one `migrate-result {json}` or `config-result {json}` line.

### Verb index

| Verb | Sub-commands | Writes | Guide |
|---|---|---|---|
| `pipelines` | `run`, `cancel`, `pause`, `resume`, `unpause-host`, `pace`, `schedule`, `auto-off` | yes | § Provisioning Haven on a target |
| `pipelines` | `active`, `hosts`, `show` | no | § Provisioning Haven on a target |
| `ocharo` | `setup` · `status` | yes · no | § Provisioning Ocharo on a target |
| `marketplace` | `setup` · `status` | yes · no | § Provisioning Haven on a target |
| `sources` | `catalog on\|off` · `processing --list`, `catalog` | yes · no | [ai-operations.md](../development/ai-operations.md), [source-catalog.md](../development/source-catalog.md) |
| `subscriptions` | `selector --set`, `state`, `adopt` · `list`, `show`, `selector`, `preview`, `diff`, `explain` | yes · no | [subscription-selectors.md](../development/subscription-selectors.md) |
| `processing` | `rerun`, `eval-set` · `status`, `budget` | yes · no | [ai-operations.md](../development/ai-operations.md) |
| `post-tags` | `prompt`, `run`, `backfill` · `report` | yes · no | [post-tags.md](../development/post-tags.md) |
| `extract` | `prompt`, `run`, `backfill` · `report` | yes · no | [extraction.md](../development/extraction.md) |
| `subjects` | `resolve`, `backfill`, `merge`, `split` · `show`, `search`, `posts`, `calendar`, `report` | yes · no | [subjects.md](../development/subjects.md) |
| `rental-terms` | `prompt` | yes | [olx-ai.md](../development/olx-ai.md) |
| `assets` | `report` | no | § Private source media |
| `migrate` | `apply` · `check`, `plan`, `sets` | yes · no | § Wheelhouse |
| `config` | `check` | no | § Wheelhouse |
| `help` (`--help`, `-h`) | none | no | prints the verb list to stdout, exits `0` |

A `--dry-run` on `run`, `resolve`, `rerun` or `adopt` writes nothing. Exit codes are the same for every one of the host's
own verbs (every verb in the index but the built-in `migrate` and `config`):

| Code | Means |
|---|---|
| `0` | done |
| `1` | refused, not found, nothing to read, a store this image may not run on, or a store error: one stderr line, no stack trace |
| `2` | usage: the verb prints its usage on stderr; an unknown first word prints `unknown verb '…'; known verbs: …` and builds no host, so nothing serves, no worker starts and the database is never opened |

The built-in `migrate` and `config` keep core's codes and end stdout with a prefixed result line, not a bare JSON object:

| Verb | `0` | `1` | `2` | `3` | Last stdout line |
|---|---|---|---|---|---|
| `migrate` | done or current | refused | failed: a script or the connection failed | busy: a migrator lock was not acquired in time | `migrate-result {json}` |
| `config check` | consistent | refused: an invalid value, an unknown key or stranding | failed: the check could not finish, such as an unreachable database, or a usage error | | `config-result {json}` |

- Core's `ServiceHost`: a first argument is a verb when it matches a registered or built-in verb exactly; one that starts
  with `-` is a host setting (a test host passes `--environment=Development`), and with no argument at all the host serves.
  Any other first word is refused; a bare `Key=value` or `/Key` gets the hint to write it as `--Key=value`.
- `help` lists the verbs in the order: the host's own verbs, then the built-in `migrate` and `config`, then `help`.
- Every own verb but `help` checks each migration set's level, then the database as a start does, once its arguments and
  input files read and before it reads the store, so a usage mistake still exits `2` with no database. A store on a
  compatible newer image's level runs. Else it writes nothing and prints one line:
  - behind, an empty database included: ``<verb>: the store is behind this image (…); run `migrate apply` first.``
  - otherwise: ``<verb>: the store does not fit this image (…); run `migrate check`.``
  - an earlier release's store: the line of [Start a new store](#start-a-new-store), led by the verb
  - a database no host starts on, such as a restored one ([Local Compose](#local-compose)):
    ``<verb>: SCFD cannot use this database: …`` with what to do
- A `--since` date with no time is midnight in Tashkent; one with a time is read as written, as UTC when it names no offset.
- A store error a host verb lets through (`DbException`, `DbUpdateException` or `TimeoutException`) ends stderr with
  ``<verb>: the store failed (…); check the database connection and run `migrate check`.``, exit `1`. It names the error's
  type and SQLSTATE, never its message; EF's own log of the failed call comes before it, with the message left out. A
  `DbUpdateException` reports the database's own inner error; any other exception still escapes, so a bug stays loud.
- A cancelled verb exits `130` only through the test overload of `ServiceVerbList.RunAsync`, whose token reaches the verb; the
  process overload passes `CancellationToken.None` to `ServiceHost`, so a deployed verb is never cancelled this way.

### A run stuck queued or running

- Symptom: `pipelines run` refuses with `already has a … run … queued|running`, or a source stops collecting.
- Read: `pipelines active` lists every queued, running and paused run with its `age`; `pipelines show
  --pipeline <id>` gives the pipeline's newest runs. A run queued long ago with no `startedAtUtc` points at the worker (§ The
  worker not ticking); a running run whose worker died is reclaimed once its lease (`Scfd:Worker:LeaseDuration`, 3 min) expires.
- Repair: `pipelines cancel --run <id>`; it fences the run's outstanding work.
- Confirm: `pipelines active` no longer lists the run, and `pipelines run` queues again.

### A host paused after a refusal

- Symptom: runs end `partial` or `failed` on a block, challenge, rate limit or waiting room, and every pipeline on that host waits.
- Read: `pipelines hosts` lists each lane with `isPaused`, the lane's `pausedUntilUtc`, `consecutiveFailures` and
  `lastChallengeType`, and its host's `hostPausedUntilUtc`, `pauseReasonType` and `retryAfterUntilUtc`. The lane pause starts at
  `Scfd:Worker:RefusalBackoff` (15 min) and doubles with each failure in a row, up to 64 times that (16 h).
- Repair: fix the cause first (a broken proxy, a pace that is too fast: `pipelines pace --source <id|key> --ms
  <1000-60000>`), then either let the lane resume once `pausedUntilUtc`, `hostPausedUntilUtc` and `retryAfterUntilUtc` have
  passed, or, after a false refusal, lift it now with `pipelines unpause-host <host> [--lane <lane>]`, which prints the
  values it cleared.
- Confirm: `pipelines hosts` shows the lane with `isPaused` false, and the next run's `pipelines show` row has no refusal.

### A pipeline turned off

- Symptom: a pipeline's schedules show `isEnabled` false with no next due time, or the pipeline's status is `paused`.
- Read: `pipelines show --pipeline <id>`: `autoOff.off` holds the turn-off's `atUtc`, `runId`, `failures` and `reasonType`
  (§ Provisioning Haven on a target); the status and `pauseReasonType` say who paused it.
- Repair: fix what the runs ended on, then `pipelines schedule --pipeline <id> --kind <kind> --on` for each row; that clears
  the turn-off and starts the count again. `pipelines auto-off --pipeline <id> --after 0` keeps a pipeline that is expected to
  fail from turning off. A pipeline the operator paused takes `pipelines resume --pipeline <id>`.
- Confirm: `pipelines show` has `autoOff.off` null, the rows enabled with a `nextDueAtUtc`, and the status `active`.

### The spend guard at hard

- Symptom: AI tags and extraction answers stop; `post-tags run` and `extract run` answer that the AI spend limit is reached.
- Read: `processing budget` prints the state (`off`, `open`, `soft`, `hard`), the spend and the limit; it exits `0` in every
  state, so read the state, not the code. `hasReadFailed: true` means the guard could not read the log and fails closed.
- Repair: raise `Scfd:Processing:Budget:LimitUsd` on the target and redeploy, or wait for the next window
  ([ai-operations.md](../development/ai-operations.md) § Spend guard). Queued rows stay queued and resume by themselves.
- Confirm: `processing budget` reads `open` or `soft`, and `post-tags report` / `extract report` show new answers.

### Boot refused on migration level

- Symptom: a deployed host exits at boot naming a migration set below the image's level; `/health` never answers. A verb
  prints `<verb>: the store is behind this image (…)` instead.
- Check compatibility with `migrate check` and list pending migrations with `migrate plan`.
- When the message says that this version starts a new schema, follow [Start a new store](#start-a-new-store). Otherwise run
  `migrate apply` with the service settings before starting the host.
- Confirm: `migrate check` passes and `/health` and `/api/system/status` answer.

### The worker not ticking

- Symptom: runs stay `queued` with no `startedAtUtc` while `/health` and `/api/system/status` stay green; no heartbeat reports
  it yet.
- Read: `/api/system/status`'s `isLocalWorkerEnabled` and the target's `Scfd:Worker:Enabled`; `pipelines active` shows the
  queue's `age`; the host log carries each tick's error.
- Repair: set `Scfd:Worker:Enabled` true where it should run, fix the error the log names (a permission or schema error:
  `migrate check`), and restart the service.
- Confirm: `pipelines active` shows the oldest run started, and `pipelines show` lists it finished.

### A Haven or operator key rotation

- Haven: `marketplace setup --profile haven --rotate-key` revokes the active `haven-supply` keys and issues one; the secret
  appears once, in the last stdout line (§ Provisioning Haven on a target). Move it into Haven's target setting without
  printing it, at a time Haven's target is ready, since the old key stops at once. Confirm with `marketplace status --profile
  haven` (one active key) and a Haven pull.
- Operator key `Scfd:Operator:ApiKey` (`hv_` + 32 letters and digits; `deploy.yml` declares none, so a target that has one
  holds it as an owner key, and locally it is `SCFD_OPERATOR_KEY`): generate a new value, replace the setting, recreate the
  service, then sign in to the console with the new key.
- Service clients: rotate the client secret in Identity; SCFD holds only the issuer, audience and grant mapping
  (§ Shared API access).

### Running two replicas

- The scheduler queues under one database lock (`scfd:scheduler`), so one replica queues each tick; the engine and the tag,
  extraction, subject and source media workers claim with row locks, so one item runs on one replica, and a replica that dies
  leaves its claims until the lease expires.
- Give both replicas the same `DataProtection:KeysPath` (§ Browser sign-in) and the same settings; run `migrate apply` once,
  before either starts.
- `Scfd:Worker:ParallelSlots` and the media worker's one copy at a time count per replica. Set `Scfd:Worker:Enabled=false` on
  a replica that should serve the API only.

### Host filtering

- A deployed target sets `AllowedHosts` to the public host plus `localhost`; the dev check in `deploy.yml` reaches the
  service by its platform-network name, so each `curl` of the descriptor's `verify` command must carry an allowed `Host`
  (`HostFilteringTests`).

## Settings

The keys below are bound from target settings and validated at boot and by `config check`; a value outside its
range fails both. The other keys are in their sections: service access (§ Shared API access), browser sign-in (§ Browser
sign-in), `Scfd:Sources:Audience` (§ Source profiles), the other `Scfd:Assets:Files` keys (§ Files service), `Scfd:Integrations`
(§ Integrations), `Scfd:PipelineStages` (§ Source stages), the spend guard
([ai-operations.md](../development/ai-operations.md) § Spend guard) and the AI keys
([post-tags.md](../development/post-tags.md), [extraction.md](../development/extraction.md), [olx-ai.md](../development/olx-ai.md),
and [subjects.md](../development/subjects.md) for `Scfd:Subjects:MatchModel`). `Ai:Module` selects no model: it holds the
in-process AI module's own settings (`RetriesPerModel` 0–10, `RetryDelay`, `DefaultMaxOutputTokens`, the image limits), an
unset key keeps the module's default, and its `ConnectionString` is always SCFD's own database, whatever the setting says.

| Key | Default | Range | Means |
|---|---|---|---|
| `Scfd:Worker:Enabled` | `true` | | whether this host runs the engine, the AI workers and the source media worker |
| `Scfd:Worker:LeaseDuration` | `00:03:00` | at least 10 s and at least `Scfd:Fetch:Timeout` + 5 s | a claim's lifetime; a dead worker's claims are reclaimed after it |
| `Scfd:Worker:PollInterval` | `00:00:02` | positive | the wait between idle queue scans |
| `Scfd:Worker:MaxItems` · `MaxRequests` · `MaxBytes` · `MaxDuration` | `2000` · `5000` · `100000000` · `01:00:00` | positive | a run's default limits where the pipeline sets none |
| `Scfd:Worker:RefusalBackoff` | `00:15:00` | positive | the first host pause after a refusal; it doubles per failure in a row, up to 64 times |
| `Scfd:Worker:ParallelSlots` | `16` | 1–64 | claims of parallel runs a worker executes at once (§ Source stages) |
| `Scfd:Worker:AutoOffAfter` | `10` | 0–1000 | failed runs in a row that turn a pipeline's schedules off; `0` never |
| `Scfd:Fetch:UserAgent` | `SCFD/0.1` | names SCFD | the user agent every source request sends |
| `Scfd:Fetch:MinimumDelay` | `00:00:02` | 2–30 s | the least gap between two requests to one host |
| `Scfd:Fetch:Timeout` | `00:01:00` | up to 10 min and at most `Scfd:Worker:LeaseDuration` - 5 s | a fetch's deadline, robots and pacing waits included; a start half of it or more away is not waited for, and the item stays queued |
| `Scfd:Fetch:MaximumResponseBytes` | `5242880` | 1 KiB–100 MiB | the largest decoded response |
| `Scfd:Fetch:MaximumRedirects` | `5` | 0–10 | same-host redirects followed |
| `Scfd:Fetch:RobotsCacheDuration` | `1.00:00:00` | positive | how long a fetched `robots.txt` is reused, plus one gap of the host |
| `Scfd:Fetch:RefusalBackoff` | `00:05:00` | at least 1 s | the fetch layer's first pause after a refusal or an HTTP or network error; repeats widen it, up to one hour. A host that answers 401 or 403 on `robots.txt` is read as disallowing everything and is asked for it again after each pause, so about once an hour |
| `Scfd:Assets:Files:SyncTimeout` | `00:00:30` | positive, up to 100 s | how long one Files call of the startup sync may take before the start fails |

`deploy.yml` declares `Scfd:Worker:Enabled` only; set the other keys as owner keys on the target, with `__` for `:` in an
environment variable (`Scfd__Worker__AutoOffAfter`).
