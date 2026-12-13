-- 086-content-source-categories: one row per external category of a content source, identified by its route
-- (docs: engineering/development/source-categories.md § The category entity).
--
--   - every source's rows share this table: the entity is a table-per-hierarchy mapping whose discriminator is
--     content_source_key, and a source's closed type reads its own rows
--   - route is the external category's route as its enum member declares it, such as /nedvizhimost/kvartiry/; the pair
--     (content_source_key, route) is the row's identity
--   - external_key is the external enum member's name in snake_case, such as real_estate_apartments_long_term_rent
--   - the internal category is not stored: a source's registry maps it from the external member when it is needed
--   - the unique constraint is declared here alone: the schema is SQL-owned and EF declares no index
--
-- A new table, so a rerun finds it there and changes nothing.

CREATE TABLE IF NOT EXISTS scfd.content_source_categories (
    id                 uuid         NOT NULL,
    content_source_key varchar(64)  NOT NULL,
    external_key       text         NOT NULL,
    route              text         NOT NULL,
    created_at         timestamptz  NOT NULL,
    updated_at         timestamptz  NOT NULL,
    CONSTRAINT pk_content_source_categories PRIMARY KEY (id),
    CONSTRAINT ux_content_source_categories_source_route UNIQUE (content_source_key, route)
);
