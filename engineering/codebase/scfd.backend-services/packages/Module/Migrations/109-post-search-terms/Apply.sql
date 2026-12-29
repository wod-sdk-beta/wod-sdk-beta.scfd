-- @contract since=v0.4.32
-- @no-transaction
-- lint-allow: expand-only the trigger function deletes only rows it wrote itself; no reader names the index it drops
-- lint-allow: published-tables every reference stays in the same SCFD set, which keeps history in public and its tables in scfd since 032
-- 109-post-search-terms: what a search matches and ranks a post by, built once per write instead of once per search
-- (docs: packages/Module/Search/search.md § Query shape). Every post a search can return has a row.
-- A vector stays in its row up to 8 kB: a ranking of every match would else look each one up in the TOAST table.
CREATE TABLE IF NOT EXISTS scfd.post_search_terms (
    post_id           uuid     NOT NULL,
    listing_type      text     NULL,
    transaction_types text[]   NULL,
    title             text     NULL,
    terms             tsvector NOT NULL,
    CONSTRAINT pk_post_search_terms PRIMARY KEY (post_id),
    CONSTRAINT fk_post_search_terms_post FOREIGN KEY (post_id) REFERENCES scfd.posts (id) ON DELETE CASCADE
) WITH (toast_tuple_target = 8160);

-- The listing facts a post states itself: its native projection's, else a BirBir apartment rental's, which its source fields mark.
CREATE OR REPLACE FUNCTION scfd.stated_listing(post_kind text, doc jsonb, OUT listing_type text, OUT transaction_types text[])
LANGUAGE sql IMMUTABLE PARALLEL SAFE AS $$
    SELECT coalesce(
            CASE WHEN native.type IN (
                'apartment','house','room','townhouse','cottage','villa','land','office','retail','warehouse','parking')
                THEN native.type END,
            CASE WHEN native.is_birbir_rental THEN 'apartment' END),
        CASE WHEN cardinality(native.transactions) > 0 THEN native.transactions
            WHEN native.is_birbir_rental THEN ARRAY['rent'] END
    FROM (
        SELECT listing #>> '{property,type}' AS type,
            ARRAY(SELECT DISTINCT offer->>'transactionType'
                FROM jsonb_array_elements(CASE WHEN jsonb_typeof(listing->'offers') = 'array'
                    THEN listing->'offers' ELSE '[]'::jsonb END) offer
                WHERE offer->>'transactionType' IN ('sale','rent','exchange','other') ORDER BY 1) AS transactions,
            post_kind = 'listing' AND doc #>> '{extras,source,schema}' = 'birbir.ad.v1'
                AND doc #>> '{extras,source,fields,propertyType}' = 'apartment'
                AND doc #>> '{extras,source,fields,transactionType}' = 'rent' AS is_birbir_rental
        FROM (SELECT CASE WHEN doc #>> '{extras,listing,schema}' = 'wod.listing.v1' THEN doc #> '{extras,listing}' END) input(listing)
    ) native
$$;

-- The store keeps the rows in step, so no writer of a post has to.
CREATE OR REPLACE FUNCTION scfd.write_post_search_terms()
RETURNS trigger
LANGUAGE plpgsql
AS $$
DECLARE
    -- Each read of the column would open the stored document again.
    doc jsonb;
BEGIN
    IF NEW.status = 'live' AND NEW.merged_into IS NULL AND NEW.purged_at IS NULL THEN
        doc := NEW.base #> '{}';
        INSERT INTO scfd.post_search_terms AS stored (post_id, listing_type, transaction_types, title, terms)
        SELECT NEW.id, stated.listing_type, stated.transaction_types, lower(btrim(doc->>'title')), scfd.search_terms(doc)
        FROM scfd.stated_listing(NEW.kind, doc) stated
        ON CONFLICT (post_id) DO UPDATE SET listing_type = EXCLUDED.listing_type,
            transaction_types = EXCLUDED.transaction_types, title = EXCLUDED.title, terms = EXCLUDED.terms
        WHERE (stored.listing_type, stored.transaction_types, stored.title, stored.terms)
            IS DISTINCT FROM (EXCLUDED.listing_type, EXCLUDED.transaction_types, EXCLUDED.title, EXCLUDED.terms);
    ELSE
        DELETE FROM scfd.post_search_terms WHERE post_id = NEW.id;
    END IF;
    RETURN NULL;
END
$$;

CREATE OR REPLACE TRIGGER trg_posts_write_search_terms
AFTER INSERT OR UPDATE OF base, kind ON scfd.posts
FOR EACH ROW EXECUTE FUNCTION scfd.write_post_search_terms();

-- A capture writes the status of its post each time, and most often the one that stands.
CREATE OR REPLACE TRIGGER trg_posts_move_search_terms
AFTER UPDATE OF status, merged_into, purged_at ON scfd.posts
FOR EACH ROW
WHEN ((OLD.status, OLD.merged_into, OLD.purged_at) IS DISTINCT FROM (NEW.status, NEW.merged_into, NEW.purged_at))
EXECUTE FUNCTION scfd.write_post_search_terms();

-- The triggers stand, so a post written meanwhile has its row already. The lock keeps a post as it was read until its row
-- stands. A post some writer holds is left out: that writer may wait for one filled before, and each would wait for the other.
INSERT INTO scfd.post_search_terms (post_id, listing_type, transaction_types, title, terms)
SELECT p.id, stated.listing_type, stated.transaction_types, lower(btrim(p.doc->>'title')), scfd.search_terms(p.doc)
FROM (
    SELECT id, kind, base #> '{}' AS doc FROM scfd.posts
    WHERE status = 'live' AND merged_into IS NULL AND purged_at IS NULL
        AND NOT EXISTS (SELECT 1 FROM scfd.post_search_terms stored WHERE stored.post_id = posts.id)
    OFFSET 0 FOR SHARE SKIP LOCKED
) p CROSS JOIN LATERAL scfd.stated_listing(p.kind, p.doc) stated
ON CONFLICT (post_id) DO NOTHING;

-- The few left out that their writer gave no row. A writer of several posts holds this lock (AdvisoryLocks.Posts) from its
-- first write to its end, so none is left that waits for a post filled here while this waits for one of its own.
DO $$
BEGIN
    PERFORM pg_advisory_xact_lock(hashtextextended('posts', 0));
    INSERT INTO scfd.post_search_terms (post_id, listing_type, transaction_types, title, terms)
    SELECT p.id, stated.listing_type, stated.transaction_types, lower(btrim(p.doc->>'title')), scfd.search_terms(p.doc)
    FROM (
        SELECT id, kind, base #> '{}' AS doc FROM scfd.posts
        WHERE status = 'live' AND merged_into IS NULL AND purged_at IS NULL
            AND NOT EXISTS (SELECT 1 FROM scfd.post_search_terms stored WHERE stored.post_id = posts.id)
        OFFSET 0 FOR SHARE
    ) p CROSS JOIN LATERAL scfd.stated_listing(p.kind, p.doc) stated
    ON CONFLICT (post_id) DO NOTHING;
END
$$;

-- The triggers write this table, so a plain build would hold every writer of a post. Rebuild on retry because an
-- interrupted concurrent build can leave an invalid index.
DROP INDEX CONCURRENTLY IF EXISTS scfd.ix_post_search_terms_terms;
CREATE INDEX CONCURRENTLY ix_post_search_terms_terms ON scfd.post_search_terms USING gin (terms);
ANALYZE scfd.post_search_terms;
DROP INDEX CONCURRENTLY IF EXISTS scfd.ix_posts_search_terms;
