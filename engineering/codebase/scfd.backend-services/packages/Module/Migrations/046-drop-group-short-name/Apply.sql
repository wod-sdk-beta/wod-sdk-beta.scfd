-- lint-allow: expand-only a cut-over with no external users: the release that runs it neither reads nor writes the column
-- 046-drop-group-short-name: drops scfd.source_groups.short_name, and its check with it. A group is shown and matched by
-- its name alone.

ALTER TABLE scfd.source_groups DROP COLUMN IF EXISTS short_name;
