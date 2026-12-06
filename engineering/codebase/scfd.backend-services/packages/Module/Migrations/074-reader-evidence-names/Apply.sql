-- lint-allow: expand-only a rename with no external users: the release that runs it reads only the new names
-- 074-reader-evidence-names: three source readers store keys of their own making in a post's extras, and they read as
-- predicates (decided 2026-12-06; docs: packages/Module/Migrations/migrations.md § Schema).
--
--   - the Domtut reader's priceNegotiable is isPriceNegotiable, in extras.source.fields of a post whose extras.source
--     schema is domtut.ad.v1
--   - the Anons projector's timeConflict is hasTimeConflict and the Instagram reader's requiresReview is isReviewRequired,
--     in extras.schemaOrg.anons and extras.schemaOrg.instagram and in extras.event.schemaOrg, the copy the event mapper
--     keeps of the same node
--   - the documents are the post envelopes (scfd.posts.base, scfd.link_readings.fields,
--     scfd.subscription_event.payload.base) and, for the Domtut key, each link of a delivered post, which keeps the
--     reading's extras.source as links[].sourceFields (scfd.subscription_event.payload.links); every other key and value stays
--   - the Telegram reader's edited is wasEdited in the evidence of a capture, which no post stores, so nothing to rewrite;
--     no content hash, num_sig or duplicate identity holds a renamed key: the content projections of Anons and Telegram
--     captures keep timeConflict and edited, which their stored hashes were taken from
--   - scfd.reader_key_rewrites first records each rename: the table, the row, the old key's path inside the document and
--     the new name; that is all the rollback restores
--   - only an old name is recorded and renamed, so a rerun finds nothing left to do and keeps the records

CREATE TABLE IF NOT EXISTS scfd.reader_key_rewrites (
    target   varchar(64) NOT NULL,
    row_id   uuid        NOT NULL,
    path     text[]      NOT NULL,
    new_name text        NOT NULL,
    CONSTRAINT pk_reader_key_rewrites PRIMARY KEY (target, row_id, path)
);

WITH envelopes AS (
    SELECT 'posts.base' AS target, id AS row_id, ARRAY[]::text[] AS parent, base AS document
    FROM scfd.posts
    UNION ALL
    SELECT 'link_readings.fields', link_id, ARRAY[]::text[], fields
    FROM scfd.link_readings
    UNION ALL
    SELECT 'subscription_event.payload', event_id, ARRAY['base'], payload -> 'base'
    FROM scfd.subscription_event
),
documents AS (
    SELECT target, row_id, parent || wanted.at AS parent, document #> wanted.at AS holder, wanted.old_key, wanted.new_key
    FROM envelopes
    CROSS JOIN (VALUES (ARRAY['extras', 'schemaOrg', 'anons'], 'timeConflict', 'hasTimeConflict'),
        (ARRAY['extras', 'event', 'schemaOrg', 'anons'], 'timeConflict', 'hasTimeConflict'),
        (ARRAY['extras', 'schemaOrg', 'instagram'], 'requiresReview', 'isReviewRequired'),
        (ARRAY['extras', 'event', 'schemaOrg', 'instagram'], 'requiresReview', 'isReviewRequired')) AS wanted(at, old_key, new_key)
    UNION ALL
    SELECT target, row_id, parent || ARRAY['extras', 'source', 'fields'], document #> ARRAY['extras', 'source', 'fields'],
        'priceNegotiable', 'isPriceNegotiable'
    FROM envelopes
    WHERE document #>> ARRAY['extras', 'source', 'schema'] = 'domtut.ad.v1'
    UNION ALL
    SELECT 'subscription_event.payload', event_id, ARRAY['links', (entry.position - 1)::text, 'sourceFields', 'fields'],
        entry.item #> ARRAY['sourceFields', 'fields'], 'priceNegotiable', 'isPriceNegotiable'
    FROM scfd.subscription_event
    CROSS JOIN LATERAL jsonb_array_elements(
            CASE WHEN jsonb_typeof(payload -> 'links') = 'array' THEN payload -> 'links' END)
        WITH ORDINALITY AS entry(item, position)
    WHERE entry.item #>> ARRAY['sourceFields', 'schema'] = 'domtut.ad.v1'
)
INSERT INTO scfd.reader_key_rewrites (target, row_id, path, new_name)
SELECT target, row_id, parent || old_key, new_key
FROM documents
WHERE jsonb_typeof(holder) = 'object' AND holder ? old_key AND NOT holder ? new_key
ON CONFLICT (target, row_id, path) DO NOTHING;

-- one name at a time, since a document can hold several
DO $$
DECLARE
    item record;
    id_column text;
BEGIN
    FOR item IN SELECT * FROM scfd.reader_key_rewrites LOOP
        id_column := CASE item.target WHEN 'posts.base' THEN 'id' WHEN 'link_readings.fields' THEN 'link_id' ELSE 'event_id' END;
        EXECUTE format('UPDATE scfd.%1$I SET %2$I = jsonb_set(%2$I #- $2, $3, %2$I #> $2, true) '
            'WHERE %3$I = $1 AND %2$I #> $2 IS NOT NULL AND %2$I #> $3 IS NULL',
            split_part(item.target, '.', 1), split_part(item.target, '.', 2), id_column)
            USING item.row_id, item.path, trim_array(item.path, 1) || item.new_name;
    END LOOP;
END
$$;
