-- lint-allow: expand-only a rename with no external users: the release that runs it reads only the new names
-- 072-saved-reading-listing-names: the saved-reading processor stores a copy of its reading's extras.listing in
-- scfd.processing_results.result.listing, which 070 and 071 left under the old names (decided 2026-12-06; docs:
-- packages/Module/Migrations/migrations.md § Schema).
--
--   - a result of schema saved-reading@1 takes the listing names 070 gave the post envelopes and keeps every other key
--     and value: listing.offers[].negotiable, .features[].present, .publisher.verified, and the listing's evidence[].path
--     and unknownValues[].path that name those
--   - scfd.copied_listing_rewrites first records each rename: the result (capture_id, processor), the path inside it, the
--     new name and, for a renamed value, the old one; that is all the rollback restores
--   - only an old name is recorded and renamed, so a rerun finds nothing left to do and keeps the records

CREATE TABLE IF NOT EXISTS scfd.copied_listing_rewrites (
    capture_id uuid   NOT NULL,
    processor  text   NOT NULL,
    path       text[] NOT NULL,
    new_name   text   NOT NULL,
    old_name   text   NULL,
    CONSTRAINT pk_copied_listing_rewrites PRIMARY KEY (capture_id, processor, path)
);

-- renamed keys: the old key's path and the new key
WITH results AS (
    SELECT capture_id, processor, result AS document
    FROM scfd.processing_results
    WHERE result ->> 'schema' = 'saved-reading@1'
),
documents AS (
    SELECT capture_id, processor, ARRAY['listing', 'publisher'] AS parent, document #> '{listing,publisher}' AS holder,
        'verified' AS old_key, 'isVerified' AS new_key
    FROM results
    UNION ALL
    SELECT capture_id, processor, ARRAY['listing', wanted.list, (entry.position - 1)::text], entry.item, wanted.old_key,
        wanted.new_key
    FROM results
    CROSS JOIN (VALUES ('offers', 'negotiable', 'isNegotiable'),
        ('features', 'present', 'isPresent')) AS wanted(list, old_key, new_key)
    CROSS JOIN LATERAL jsonb_array_elements(
            CASE WHEN jsonb_typeof(document #> ARRAY['listing', wanted.list]) = 'array'
                THEN document #> ARRAY['listing', wanted.list] END)
        WITH ORDINALITY AS entry(item, position)
)
INSERT INTO scfd.copied_listing_rewrites (capture_id, processor, path, new_name)
SELECT capture_id, processor, parent || old_key, new_key
FROM documents
WHERE jsonb_typeof(holder) = 'object' AND holder ? old_key AND NOT holder ? new_key
ON CONFLICT (capture_id, processor, path) DO NOTHING;

-- renamed values: the listing's pointers to a renamed field
INSERT INTO scfd.copied_listing_rewrites (capture_id, processor, path, new_name, old_name)
SELECT capture_id, processor, ARRAY['listing', pointers.list, (entry.position - 1)::text, 'path'],
    CASE WHEN entry.item ->> 'path' = '/publisher/verified' THEN '/publisher/isVerified'
        ELSE regexp_replace(entry.item ->> 'path', '/negotiable$', '/isNegotiable') END,
    entry.item ->> 'path'
FROM scfd.processing_results
CROSS JOIN (VALUES ('evidence'), ('unknownValues')) AS pointers(list)
CROSS JOIN LATERAL jsonb_array_elements(
        CASE WHEN jsonb_typeof(result #> ARRAY['listing', pointers.list]) = 'array'
            THEN result #> ARRAY['listing', pointers.list] END)
    WITH ORDINALITY AS entry(item, position)
WHERE result ->> 'schema' = 'saved-reading@1'
    AND (entry.item ->> 'path' = '/publisher/verified' OR entry.item ->> 'path' ~ '^/offers/[0-9]+/negotiable$')
ON CONFLICT (capture_id, processor, path) DO NOTHING;

-- one name at a time, since a result can hold several
DO $$
DECLARE
    item record;
BEGIN
    FOR item IN SELECT * FROM scfd.copied_listing_rewrites LOOP
        IF item.old_name IS NULL THEN
            UPDATE scfd.processing_results
            SET result = jsonb_set(result #- item.path, trim_array(item.path, 1) || item.new_name, result #> item.path, true)
            WHERE capture_id = item.capture_id AND processor = item.processor
                AND result #> item.path IS NOT NULL AND result #> (trim_array(item.path, 1) || item.new_name) IS NULL;
        ELSE
            UPDATE scfd.processing_results SET result = jsonb_set(result, item.path, to_jsonb(item.new_name), false)
            WHERE capture_id = item.capture_id AND processor = item.processor AND result #>> item.path = item.old_name;
        END IF;
    END LOOP;
END
$$;
