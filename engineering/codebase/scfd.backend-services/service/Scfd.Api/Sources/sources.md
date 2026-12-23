# Sources/

The `sources` host verb (`ContentSourcesVerb`) supports offline upgrades, processing mode reports and catalog
switches. The `processing` and `catalog` commands mirror `GET api/content-sources` and
`GET|PUT api/content-sources/catalog` without an operator token. Package sync initializes each new source's
processing mode from the host's `DefaultModelProcessingMode` and preserves existing source settings. No verb or
route changes a stored mode. See `engineering/development/source-catalog.md` for the catalog gates.

## Rules

- the sources are one shared pool, so the verb takes no tenant
- a `key` that matches several sources is refused, and nothing is listed until every selector has resolved
- exit codes: `0` done, `1` refused or nothing selected, `2` usage

## prepare-upgrade

`dotnet Scfd.Api.dll sources prepare-upgrade --confirm <database> [--repair-037]` prepares an existing
database offline. It writes progress to stdout and refusals to stderr. Run it from the new image before
the migration job and host startup. Follow
[Upgrade a legacy database](../../../../../deployment/deployment.md#upgrade-a-legacy-database)
for the supported journals, Files access, recovery and the remaining migration steps.

## catalog

- `sources catalog [--state new|on|off]` lists the catalog's entries: key, catalog, name, kind, hosts, channels, state, who
  changed it and when, and the sources it set up
- `sources catalog on <key>` syncs the loaded packages, then turns the entry on, setting a `new` one up first with schedules
  off; a failed sync exits `1` and switches nothing
- `sources catalog off <key>` turns an entry off
- each writes one JSON line to stdout: `{"entries":[…]}` for the list, `{"entry":{…}}` for a switch
- a switch is recorded as changed by `operator-key`; an unknown key or a set-up that fails exits `1` with the reason on
  stderr, and the record stays as it was

## processing

- `sources processing --list [--source …]... [--publisher …]...` writes nothing; with no `--source` or `--publisher` it lists
  every source
- a source is an id or a `key` (`afisha_uz_website`); a publisher is a content publisher's name without regard to case; a source
  named by both is listed once
- stdout carries one line per source: `<id> <key> <mode>`
- stderr carries the refusals
