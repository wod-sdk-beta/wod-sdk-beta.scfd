-- Older code shows each group by its name; the short names are forgotten, never the groups.
ALTER TABLE harvest_source_groups
    DROP COLUMN IF EXISTS short_name;
