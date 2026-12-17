# Sources/

The `sources` host verb (`ContentSourcesVerb`): lists each source's model-processing mode and switches the instance's source
catalog from the deployed host, so a platform job reads and switches them with no operator token (`dotnet Scfd.Api.dll sources …`).
It is the verb form of `GET api/content-sources` and of `GET|PUT api/content-sources/catalog`; a source's mode is its package
declaration's, and no verb sets it.
The catalog's gates: `engineering/development/source-catalog.md`.

## Rules

- the sources are one shared pool, so the verb takes no tenant
- a `key` that matches several sources is refused, and nothing is listed until every selector has resolved
- exit codes: `0` done, `1` refused or nothing selected, `2` usage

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
