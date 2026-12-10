# Sources/

The `sources` host verb (`PostSourcesVerb`): reads and sets each source's model-processing mode and the instance's source
catalog from the deployed host, so a platform job switches sources with no operator token (`dotnet Scfd.Api.dll sources …`).
It is the verb form of `PUT api/post-sources/{id}` `{ "modelProcessing": … }` and of `GET|PUT api/post-sources/catalog`.
The catalog's gates: `engineering/development/source-catalog.md`.

## Rules

- the sources are one shared pool, so the verb takes no tenant
- a `key` that matches several sources is refused, and nothing is changed until every selector has resolved
- exit codes: `0` done, `1` refused or nothing selected, `2` usage

## catalog

- `sources catalog [--state new|on|off]` lists the catalog's entries: key, catalog, name, kind, hosts, channels, state, who
  changed it and when, and the sources it set up
- `sources catalog on <key>` turns an entry on, setting a `new` one up first with schedules and model processing off
- `sources catalog off <key>` turns an entry off
- each writes one JSON line to stdout: `{"entries":[…]}` for the list, `{"entry":{…}}` for a switch
- a switch is recorded as changed by `operator-key`; an unknown key or a set-up that fails exits `1` with the reason on
  stderr, and the record stays as it was

## processing

- `sources processing (--source <id|key>... | --publisher <name>...) --mode off|manual|auto` sets the mode of every source
  named
- a source is an id or a `key` (`afisha_uz_website`); a publisher is a post publisher's name without regard to case; a source
  named by both is set once
- `sources processing --list [--source …]... [--publisher …]...` writes nothing; with no `--source` or `--publisher` it lists
  every source
- stdout carries one line per source: `<id> <key> <old> -> <new>` when setting (an unchanged source reads `auto -> auto` and
  is not written), `<id> <key> <mode>` when listing
- stderr carries the refusals and a count
