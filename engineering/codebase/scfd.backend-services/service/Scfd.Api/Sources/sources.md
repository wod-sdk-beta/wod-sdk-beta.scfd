# Sources/

The `sources` host verb (`ContentSourcesVerb`) lists the source catalog and turns its entries on and off. It mirrors
`GET|PUT api/content-sources/catalog` without an operator token. See `engineering/development/source-catalog.md` for the
catalog gates.

## Rules

- the sources are one shared pool, so the verb takes no tenant
- exit codes: `0` done, `1` refused, `2` usage

## catalog

- `sources catalog [--state new|on|off]` lists the catalog's entries: key, catalog, name, kind, hosts, channels, state, who
  changed it and when, and the sources it set up
- `sources catalog on <key>` syncs the loaded packages, then turns the entry on, setting a `new` one up first with schedules
  off; a failed sync exits `1` and switches nothing
- `sources catalog off <key>` turns an entry off
- each writes one JSON line to stdout: `{"entries":[…]}` for the list, `{"entry":{…}}` for a switch
- a switch is recorded as changed by `operator-key`; an unknown key or a set-up that fails exits `1` with the reason on
  stderr, and the record stays as it was
