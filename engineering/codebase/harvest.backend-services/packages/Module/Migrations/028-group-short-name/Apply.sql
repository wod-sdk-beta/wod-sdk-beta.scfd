-- 028-group-short-name: a group's short display name, such as "Afisha Uzb" for "Afisha Uzbekistan". The group's name stays its
-- identity key: setup and selectors match groups by name, never by short name. Null means the console shows the name.
ALTER TABLE harvest_source_groups
    ADD COLUMN IF NOT EXISTS short_name text NULL
        CONSTRAINT ck_harvest_source_groups_short_name CHECK (short_name IS NULL OR char_length(short_name) BETWEEN 1 AND 40);
