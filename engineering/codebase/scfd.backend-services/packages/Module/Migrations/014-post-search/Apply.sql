-- 014-post-search: what a search matches and ranks a post by, and the result a search pages through (docs:
-- packages/Module/Search/search.md § Query shape).

-- The first or the last day a stated date means: a year or a month alone spans all of its days.
CREATE OR REPLACE FUNCTION scfd.search_date_boundary(value text, upper_bound boolean) RETURNS date
LANGUAGE sql IMMUTABLE PARALLEL SAFE AS $$
    WITH candidate AS (
        SELECT btrim(value) AS original
    ), normalized AS (
        SELECT length(original) AS precision_length, CASE
            WHEN original ~ '^[0-9]{4}$' THEN original || '-01-01'
            WHEN original ~ '^[0-9]{4}-[0-9]{2}$' THEN original || '-01'
            WHEN original ~ '^[0-9]{4}-[0-9]{2}-[0-9]{2}($|[T ][0-9]{2}:[0-9]{2})' THEN left(original, 10)
        END AS iso
        FROM candidate
    ), valid AS (
        SELECT precision_length, CASE WHEN pg_input_is_valid(iso, 'date') THEN iso::date END AS first_day
        FROM normalized
    )
    SELECT CASE
        WHEN upper_bound AND precision_length = 4 THEN (first_day + interval '1 year' - interval '1 day')::date
        WHEN upper_bound AND precision_length = 7 THEN (first_day + interval '1 month' - interval '1 day')::date
        ELSE first_day
    END
    FROM valid;
$$;

-- The spans an event post covers: the dates its source stated, else the occurrences extraction read.
CREATE OR REPLACE FUNCTION scfd.search_event_spans(source_dates jsonb, occurrences jsonb) RETURNS TABLE(starts date, ends date)
LANGUAGE sql IMMUTABLE PARALLEL SAFE AS $$
    WITH dates AS MATERIALIZED (
        SELECT item->>'roleType' AS role,
            scfd.search_date_boundary(item->>'value', false) AS first_day,
            scfd.search_date_boundary(item->>'value', true) AS last_day,
            scfd.search_date_boundary(item->>'end', true) AS explicit_end
        FROM jsonb_array_elements(CASE WHEN jsonb_typeof(source_dates) = 'array' THEN source_dates ELSE '[]'::jsonb END) item
        WHERE item->>'roleType' IN ('start', 'end') AND coalesce(item->>'certaintyType', 'stated') = 'stated'
    ), source_starts AS MATERIALIZED (
        SELECT * FROM dates WHERE role = 'start' AND first_day IS NOT NULL
    ), paired_end AS (
        SELECT max(last_day) AS last_day FROM dates
        WHERE role = 'end' AND last_day IS NOT NULL
        HAVING count(*) = 1 AND (SELECT count(*) FROM source_starts) = 1
    )
    SELECT first_day,
        coalesce(CASE WHEN explicit_end >= first_day THEN explicit_end END,
                 (SELECT last_day FROM paired_end WHERE last_day >= first_day), last_day)
    FROM source_starts
    UNION ALL
    SELECT first_day, coalesce(CASE WHEN explicit_end >= first_day THEN explicit_end END, last_day)
    FROM (
        SELECT scfd.search_date_boundary(item->>'starts', false) AS first_day,
            scfd.search_date_boundary(item->>'starts', true) AS last_day,
            scfd.search_date_boundary(item->>'ends', true) AS explicit_end
        FROM jsonb_array_elements(CASE WHEN jsonb_typeof(occurrences) = 'array' THEN occurrences ELSE '[]'::jsonb END) item
        WHERE coalesce(item->>'certaintyType', 'stated') = 'stated'
    ) extraction
    WHERE first_day IS NOT NULL AND NOT EXISTS (SELECT 1 FROM source_starts);
$$;

-- What a post is found by beside its title and text: its English title, the places it names and its tags.
CREATE OR REPLACE FUNCTION scfd.search_metadata(doc jsonb) RETURNS text
LANGUAGE sql IMMUTABLE PARALLEL SAFE RETURN
    coalesce(left(doc #>> '{extras,postTags,titleEn}', 400), '') || ' ' ||
    left(array_to_string(ARRAY(
        SELECT item->>'text' FROM jsonb_array_elements(
            CASE WHEN jsonb_typeof(doc #> '{location,mentions}') = 'array'
                THEN doc #> '{location,mentions}' ELSE '[]'::jsonb END) item LIMIT 8
    ), ' '), 500) || ' ' ||
    left(array_to_string(ARRAY(
        SELECT replace(replace(split_part(item->>'tag', ':', 2), '/', ' '), '-', ' ')
        FROM jsonb_array_elements(
            CASE WHEN jsonb_typeof(doc->'tags') = 'array' THEN doc->'tags' ELSE '[]'::jsonb END) item
        WHERE split_part(item->>'tag', ':', 1) IN ('type', 'domain', 'topic') LIMIT 64
    ), ' '), 800);

CREATE OR REPLACE FUNCTION scfd.search_terms(doc jsonb) RETURNS tsvector
LANGUAGE sql IMMUTABLE PARALLEL SAFE RETURN
    setweight(to_tsvector('simple', coalesce(left(doc->>'title', 600), '')), 'A') ||
    setweight(to_tsvector('simple', scfd.search_metadata(doc)), 'B') ||
    setweight(to_tsvector('simple', coalesce(left(doc->>'text', 5000), '')), 'C');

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

-- One row per post a search can return, built once per write instead of once per search. A vector stays in its row up
-- to 8 kB: a ranking of every match would else look each one up in the TOAST table.
CREATE TABLE IF NOT EXISTS scfd.post_search_terms (
    post_id           uuid     NOT NULL,
    listing_type      text     NULL,
    transaction_types text[]   NULL,
    title             text     NULL,
    terms             tsvector NOT NULL,

    CONSTRAINT pk_post_search_terms PRIMARY KEY (post_id),
    CONSTRAINT fk_post_search_terms_post FOREIGN KEY (post_id) REFERENCES scfd.posts (id) ON DELETE CASCADE
) WITH (toast_tuple_target = 8160);

CREATE INDEX IF NOT EXISTS ix_post_search_terms_terms ON scfd.post_search_terms USING gin (terms);

-- The store keeps the rows in step, so no writer of a post has to.
CREATE OR REPLACE FUNCTION scfd.write_post_search_terms() RETURNS trigger
LANGUAGE plpgsql AS $$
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

CREATE OR REPLACE TRIGGER trg_posts_write_search_terms AFTER INSERT OR UPDATE OF base, kind ON scfd.posts
    FOR EACH ROW EXECUTE FUNCTION scfd.write_post_search_terms();
-- A capture writes the status of its post each time, and most often the one that stands.
CREATE OR REPLACE TRIGGER trg_posts_move_search_terms AFTER UPDATE OF status, merged_into, purged_at ON scfd.posts
    FOR EACH ROW WHEN ((OLD.status, OLD.merged_into, OLD.purged_at) IS DISTINCT FROM (NEW.status, NEW.merged_into, NEW.purged_at))
    EXECUTE FUNCTION scfd.write_post_search_terms();

-- The result of one search, kept a while so its pages agree and the same request may use it again.
CREATE TABLE IF NOT EXISTS scfd.search_snapshots (
    id                         uuid        NOT NULL,
    tenant_id                  uuid        NULL,
    request_hash               bytea       NULL,
    criteria                   jsonb       NOT NULL,
    method                     jsonb       NOT NULL,
    page_size                  integer     NOT NULL,
    is_candidate_limit_reached boolean     NOT NULL,
    reusable_until             timestamptz NULL,
    expires_at                 timestamptz NOT NULL,

    CONSTRAINT pk_search_snapshots PRIMARY KEY (id),
    CONSTRAINT ck_search_snapshots_page_size CHECK (page_size BETWEEN 1 AND 500)
);

CREATE INDEX IF NOT EXISTS ix_search_snapshots_reuse ON scfd.search_snapshots (request_hash, reusable_until DESC, id DESC)
    WHERE request_hash IS NOT NULL;
CREATE INDEX IF NOT EXISTS ix_search_snapshots_expiry ON scfd.search_snapshots (expires_at);

CREATE TABLE IF NOT EXISTS scfd.search_matches (
    search_id uuid             NOT NULL,
    position  integer          NOT NULL,
    post_id   uuid             NOT NULL,
    link_id   uuid             NOT NULL,
    revision  integer          NOT NULL,
    closeness double precision NOT NULL,

    CONSTRAINT pk_search_matches PRIMARY KEY (search_id, position),
    CONSTRAINT fk_search_matches_search FOREIGN KEY (search_id) REFERENCES scfd.search_snapshots (id) ON DELETE CASCADE,
    CONSTRAINT ck_search_matches_position CHECK (position > 0),
    CONSTRAINT ck_search_matches_closeness CHECK (closeness BETWEEN 0 AND 1)
);
