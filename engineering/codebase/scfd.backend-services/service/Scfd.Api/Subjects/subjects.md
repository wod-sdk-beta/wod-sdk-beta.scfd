# Subjects/

The `subjects` host verb (`SubjectsVerb`): operates the subject layer from the deployed host. The layer's model, cadence and
reads: `engineering/development/subjects.md`.

## Sub-commands

- `resolve --post <id> [--dry-run]` binds a post's done extraction answers now; a dry run writes nothing
- `backfill [--since <date>] [--limit N]` queues posts whose answers have no relation or flag yet
- `show --id <id>` prints the subject, its occurrences by year and each relation's post, role and source
- `search --q <text> [--type event|listing] [--domain <key>] [--limit N]` prints subjects whose name or alias is similar,
  with their years
- `merge --from <id> --into <id>` and `split --a <id> --b <id>` correct subjects
- `posts --id <id> [--year N] [--role R] [--limit N] [--cursor C]` prints one page of the subject's posts from every source,
  newest posted first, as `GET api/subjects/{id}/posts` does: role, source, link, posted date and title
- `calendar --from <date> --to <date> [--domain <key>] [--type event|listing]` prints the occurrences overlapping the window,
  predicted ones marked, as `GET api/subjects/calendar` does
- `report` prints counts by type, cadence and status and the open unsure flags

## Output

- every sub-command prints one JSON line, except `show`, `search`, `posts` and `calendar`, which print one JSON document
- none prints post text beyond titles
- exit codes: `0` success, `1` a refusal, `2` invalid arguments
