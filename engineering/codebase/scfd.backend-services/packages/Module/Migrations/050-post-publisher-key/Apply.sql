-- lint-allow: expand-only a cut-over with no external users: the release that runs it writes a key on every publisher
-- lint-allow: index-concurrently post_publishers holds a few hundred rows at most, so the build blocks its writes for no noticeable time
-- 050-post-publisher-key: every post publisher gets a key, a slug unique among publishers. A publisher takes the catalog
-- key of its sources without the product prefix (ocharo., marketplace.): the key most of its sources carry, then the one
-- on its oldest source, then the first in order. A publisher with no catalog source takes a slug of its name, or
-- 'publisher' when the name leaves the slug empty. A taken key gets -2, -3 and on: catalog keys are claimed before names,
-- by the publisher with more sources of the key, then the older one. A rerun fills only the publishers with no key.
-- sources.catalog_key and scfd.catalog_sources stay.

ALTER TABLE scfd.post_publishers ADD COLUMN IF NOT EXISTS key varchar(64);

DO $$
DECLARE
    item record;
    candidate text;
    ordinal integer;
BEGIN
    FOR item IN
        WITH carried AS (
            SELECT s.post_publisher_id AS publisher_id,
                   regexp_replace(s.catalog_key, '^(ocharo|marketplace)\.', '') AS value,
                   count(*) AS sources,
                   min(s.created_at) AS first_at
            FROM scfd.sources s
            WHERE s.post_publisher_id IS NOT NULL AND s.catalog_key IS NOT NULL
            GROUP BY 1, 2),
        chosen AS (
            SELECT DISTINCT ON (publisher_id) publisher_id, value, sources
            FROM carried
            ORDER BY publisher_id, sources DESC, first_at, value COLLATE "C")
        SELECT p.id,
               -- the slug of RegistrationRules.DerivePostPublisherKey: accents and apostrophes dropped, the rest hyphened
               coalesce(nullif(rtrim(left(btrim(regexp_replace(regexp_replace(
                   lower(normalize(coalesce(c.value, p.name), NFKD)),
                   '[̀-ͯʻʼ‘’''`]', '', 'g'),
                   '[^a-z0-9]+', '-', 'g'), '-'), 64), '-'), ''), 'publisher') AS slug
        FROM scfd.post_publishers p
        LEFT JOIN chosen c ON c.publisher_id = p.id
        WHERE p.key IS NULL
        ORDER BY (c.publisher_id IS NULL), c.sources DESC, p.created_at, p.id
    LOOP
        candidate := item.slug;
        ordinal := 1;
        WHILE EXISTS (SELECT 1 FROM scfd.post_publishers WHERE key = candidate) LOOP
            ordinal := ordinal + 1;
            candidate := rtrim(left(item.slug, 63 - length(ordinal::text)), '-') || '-' || ordinal;
        END LOOP;
        UPDATE scfd.post_publishers SET key = candidate WHERE id = item.id;
    END LOOP;
END
$$;

ALTER TABLE scfd.post_publishers ALTER COLUMN key SET NOT NULL;

CREATE UNIQUE INDEX IF NOT EXISTS ux_post_publishers_key ON scfd.post_publishers (key);
