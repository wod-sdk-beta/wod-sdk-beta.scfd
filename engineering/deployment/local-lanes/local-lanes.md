# Local lanes

*Last updated: 2026-12-15*

Two local SCFD instances that keep running side by side, both from ONE image, `scfd:master-local`, built from this working tree:
the Ocharo lane (Afisha) and the Haven lane (listings). They let the console be reviewed on both sites at once;
`engineering/scripts/lanes.sh rebuild` brings both up to date after any change. The image serves the API and the console on the
same origin, port 8080 inside, loopback outside.

| | Ocharo lane | Haven lane |
|---|---|---|
| Compose project | `scfd-lane-ocharo` | `scfd-lane-haven` |
| URL | `http://127.0.0.1:18451/` | `http://127.0.0.1:18452/` |
| Env file | `ocharo/.env` | `haven/.env` |
| Database | `scfd_ocharo`, volume `scfd-lane-ocharo_sources-database` | `scfd_haven`, volume `scfd-lane-haven_sources-database` |
| Worker | on; no schedule, so it runs only what a verb queues | off, always |
| Data | live: one bounded capture per Afisha pipeline | a snapshot of the `harvest-haven-olx` database, taken once |
| Model processing | `off`, no AI key | the snapshot's stored AI answers only, no AI key |

## Commands

Before the first `up` or `rebuild` on PostgreSQL 19, [migrate each populated lane](../deployment.md#local-compose)
separately. Rebuilding the service image does not migrate its database.

```sh
engineering/scripts/lanes.sh rebuild      # build the image from the working tree, recreate both lanes, print status
engineering/scripts/lanes.sh build        # the image only
engineering/scripts/lanes.sh up           # both lanes from the current image; volumes kept
engineering/scripts/lanes.sh status       # health, URL, and the version and sourceRevision each console reports
engineering/scripts/lanes.sh down         # stop both, keep the volumes
engineering/scripts/lanes.sh logs ocharo  # or haven; the last 200 lines, add -f to follow
engineering/scripts/lanes.sh instagram ocharo  # or haven; enter the Instagram connection, restart that lane (below)
```

- `build` first builds the console on the host (`pnpm --filter "@scfd/web..." build` in
  `engineering/codebase/scfd.frontend-services`: type check, then vite), then runs `docker build` with BuildKit over
  `engineering/codebase` using `Dockerfile.local`, which takes the host-built `apps/web/dist` as the named build context
  `console`. A failed host build stops the command before any image is built. `APP_VERSION` is the newest
  `engineering/planning/version-track/v{X.Y}/` folder name plus `-local.<git short sha>`, and `VCS_REF` is the HEAD
  sha; vite writes both into `/scfd-console.json` as `version` and `sourceRevision`. The version moves with the
  commit, not with uncommitted edits: the image content does.
- The console is built on the host, from the working tree's own `node_modules`, not by the main Dockerfile's console stage.
  `build` installs nothing, so `node_modules` must already be there.
- `up` recreates a lane's `scfd` container only when the image or its settings changed. Both lanes share the one image, so after
  a `rebuild` they report the same `version` and `sourceRevision`.

## Env files

`ocharo/.env` and `haven/.env` are ignored by the repo's `.gitignore` (`git check-ignore -v` confirms it), owner-only,
and hold the database name and password, the operator key, the port, the worker flag, the source audience, the Files
service and, once entered, the Instagram connection. Each lane has its own password and its own operator key. The console's sign-in screen asks for the lane's operator key;
copy it without printing it:

```sh
grep '^SCFD_OPERATOR_KEY=' engineering/deployment/local-lanes/ocharo/.env | cut -d= -f2- | tr -d '\n' | pbcopy
```

`lanes.sh` creates no missing file: write it once, with the secrets from `openssl rand` going straight into it
(`SCFD_DB_PASSWORD` from `openssl rand -hex 24`, `SCFD_OPERATOR_KEY` as `hv_` plus `openssl rand -hex 16`); never overwrite a
lane's file while its volume holds data, since the database keeps the old password. `SCFD_WORKER_ENABLED` is `true` for Ocharo
and `false` for Haven; `lanes.sh up` refuses to start while the Haven value is not `false`.

Each file also sets `SCFD_FILES_URL`, the root URL of a Files service the container reaches, and `SCFD_FILES_KEY` when
that service asks for a key. Nothing generates them and no lane starts a Files service; without the URL, Compose
refuses every command on the lane ([Files service](../deployment.md#files-service)).

## Ocharo lane

Start the lane (`lanes.sh up`), then provision it inside the container, from `/app`:

```sh
docker exec scfd-lane-ocharo-scfd-1 dotnet Scfd.Api.dll ocharo setup \
  --publisher afisha --selector --run
docker exec scfd-lane-ocharo-scfd-1 dotnet Scfd.Api.dll ocharo status
```

`--run` queues one bounded capture per pipeline for the running worker. Never add `--schedules`: nothing in this lane
runs by itself. Sourcing keeps its rules (read directly, identified, inside `robots.txt`, paced); a source that
refuses is left as it is. Posts are read with the operator key from the env file, inside the shell command:
`KEY="$(sed -n 's/^SCFD_OPERATOR_KEY=//p' …/ocharo/.env)"` then `curl -H "X-Api-Key: $KEY" …`, never printed.

## Haven lane

The Haven lane starts from a SNAPSHOT of the `harvest-haven-olx` database, so the listing console has real posts and
AI answers; it is not live. Its worker stays off: the snapshot carries live schedules for OLX, Joymee and BirBir, and
a running worker would collect from this machine's IP. Seed it once, before the lane's `scfd` container first
starts, with the image built (`lanes.sh build`):

1. `docker compose -p scfd-lane-haven -f local-lanes/compose.yml --env-file local-lanes/haven/.env up -d --wait database`
2. In `scfd-lane-haven-database-1`, create a second database `haven_snapshot`. Stream `pg_dump -U "$POSTGRES_USER" -d
   "$POSTGRES_DB" --no-owner --no-acl` from `harvest-haven-olx-database-1` (read only) into `psql -v ON_ERROR_STOP=1` on it,
   with no file in between.
3. Read the snapshot's journal: `SELECT max(ordinal), min(name) FILTER (WHERE ordinal = 1)` from
   `public.scfd_migration_history`. `access` first is this schema: restore it into the lane's own database instead and skip
   step 4. `baseline` is the earlier one: it must stand at `117`, so bring it there with the last release that carried it.
4. [Move the rows](../deployment.md#move-the-old-rows) from `haven_snapshot` into the lane's database, inside the container
   (`docker exec -it scfd-lane-haven-database-1 bash`): `export PGUSER=$POSTGRES_USER OLD=haven_snapshot NEW=$POSTGRES_DB`, and no
   `createdb`, since the lane's database stands. Its `migrate apply` is, from outside,
   `docker compose -p scfd-lane-haven -f local-lanes/compose.yml --env-file local-lanes/haven/.env run --rm scfd migrate`.
5. Run the [restored-store SQL](../deployment.md#local-compose) with `psql` in the lane's database. The new cluster's
   transaction counter starts below the numbers the snapshot's events hold, and the host refuses such a store.
6. `lanes.sh up`.

Keys, settings and AI configuration of the source stack are not copied; the lane's operator key is its own. To take a
fresh snapshot, remove the lane's volume by hand (a deliberate step; no script does it) and repeat the steps.

## Instagram connection

The host the lanes run composes no Instagram collector, so the connection has no reader yet ([Instagram](../instagram.md)). To
store it for a lane, run from the repo root (`haven` works the same):

```sh
engineering/scripts/lanes.sh instagram ocharo
```

- It asks for the Meta access token and the Instagram professional account ID, both hidden (nothing echoes), then the
  Graph version, shown, default `v24.0`. The ID is the Instagram professional account's, never a Facebook Page ID. A
  bad answer (empty or unsafe token, an ID that is not digits, a version that is not `vN.0`) stops the command before
  anything is written.
- It writes `SCFD_INSTAGRAM_ACCESS_TOKEN`, `SCFD_INSTAGRAM_PROFESSIONAL_ACCOUNT_ID` and
  `SCFD_INSTAGRAM_API_VERSION` into `local-lanes/<lane>/.env` and nothing else: other keys stay, a repeat run
  updates the three in place, the file stays owner-only, and the swap is atomic. That file is git-ignored.
- It then recreates only that lane's `scfd` container (`up -d --no-build --wait scfd`: no image build, the database untouched)
  and prints the key names, the lengths of the token and the ID, the Graph version and `restart done`; it never prints the token
  or the ID.
- `compose.yml` hands the keys to the host as `Scfd__Instagram__AccessToken`, `__ProfessionalAccountId` and `__ApiVersion`, with
  `SCFD_INSTAGRAM_BASE_ADDRESS` (default `https://graph.facebook.com/`) and `SCFD_INSTAGRAM_REQUESTS_PER_HOUR` (default `120`)
  as optional hand-added keys. The connection alone collects nothing: publishers and schedules live in SCFD tables
  (`../instagram.md`).
- To clear it, delete those three lines from `local-lanes/<lane>/.env`, then `lanes.sh up` (Compose recreates the
  container, its environment changed).
- To exercise the write logic without Docker or a real lane: `LANES_ENV_DIR=<dir> LANES_NO_DOCKER=1 lanes.sh
  instagram ocharo` reads and writes `<dir>/ocharo/.env` and skips every docker call.

## Files

| File | Is |
|---|---|
| `compose.yml` | the one parametrised Compose file: `database` (PostgreSQL 19) and `scfd` (`image: scfd:master-local`, never built or pulled here) |
| `Dockerfile.local` | the image's recipe: the main Dockerfile's `build` and `final` stages, with the console copied from a host build |
| `ocharo/.env` · `haven/.env` | each lane's own settings and secrets (ignored) |
| `../../scripts/lanes.sh` | the build, up, status, down, logs and instagram commands |

The reference Compose file, `../docker-compose.yml`, and `../deployment.md` § Local Compose stay the route for a
one-off preview built into its own image.
