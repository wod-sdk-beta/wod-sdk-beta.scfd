-- lint-allow: expand-only a rewrite of stored values with no external users: the release that runs it reads only the wod ids
-- 083-wod-schema-ids: the wire schema ids moved from wow2.* to wod.* in code (event, post and listing: wow2.event.v1,
-- wow2.post.v1, wow2.listing.v1 became wod.event.v1, wod.post.v1, wod.listing.v1; 2026-12-10, d5bf6e59) without a data
-- change, so a store that ran before then still holds the old ids: the schema column of scfd.subscriptions, and the
-- `schema` values inside the stored documents (a post's base.schema and extras.listing.schema, a delivered event's payload,
-- a link reading's fields). Rewrites each of them to the wod id. A rerun finds nothing left to do
-- (docs: packages/Module/Migrations/migrations.md § Schema).

UPDATE scfd.subscriptions
SET schema = regexp_replace(schema, '^wow2\.', 'wod.')
WHERE schema ~ '^wow2\.(event|post|listing)\.v[0-9]+$';

-- Every jsonb column of the scfd schema, so a document table added since is covered as well: a JSON string value that is
-- exactly an old id changes, nothing else does (no key and no other value holds the `wow2.` prefix between quotes).
DO $$
DECLARE
    item record;
BEGIN
    FOR item IN
        SELECT table_name, column_name
        FROM information_schema.columns
        WHERE table_schema = 'scfd' AND data_type = 'jsonb'
        ORDER BY table_name, column_name
    LOOP
        EXECUTE format(
            'UPDATE scfd.%1$I SET %2$I = regexp_replace(%2$I::text, ''"wow2\.((?:event|post|listing)\.v[0-9]+)"'', ''"wod.\1"'', ''g'')::jsonb '
            'WHERE %2$I::text ~ ''"wow2\.(event|post|listing)\.v[0-9]+"''',
            item.table_name, item.column_name);
    END LOOP;
END
$$;
