-- @no-transaction
-- Keep the search projection small and independent of the envelope's transport and bookkeeping fields.
CREATE OR REPLACE FUNCTION harvest_search_metadata(doc jsonb) RETURNS text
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

CREATE OR REPLACE FUNCTION harvest_search_text(doc jsonb, summary text) RETURNS text
LANGUAGE sql IMMUTABLE PARALLEL SAFE RETURN
    coalesce(left(doc->>'title', 600), '') || E'\n' ||
    coalesce(left(summary, 600), '') || E'\n' ||
    harvest_search_metadata(doc) || E'\n' ||
    coalesce(left(doc->>'text', 5000), '');

CREATE OR REPLACE FUNCTION harvest_search_terms(doc jsonb) RETURNS tsvector
LANGUAGE sql IMMUTABLE PARALLEL SAFE RETURN
    setweight(to_tsvector('simple', coalesce(left(doc->>'title', 600), '')), 'A') ||
    setweight(to_tsvector('simple', harvest_search_metadata(doc)), 'B') ||
    setweight(to_tsvector('simple', coalesce(left(doc->>'text', 5000), '')), 'C');

-- A replaceable vector cache over the current projection. PostgreSQL's stock image supports real[].
CREATE TABLE IF NOT EXISTS harvest_post_embeddings (
    container_id uuid NOT NULL,
    post_id uuid NOT NULL,
    model text NOT NULL CHECK (model <> ''),
    content_hash bytea NOT NULL CHECK (octet_length(content_hash) = 32),
    embedding real[] NOT NULL CHECK (array_ndims(embedding) = 1 AND cardinality(embedding) BETWEEN 1 AND 4096),
    PRIMARY KEY (container_id, post_id),
    FOREIGN KEY (container_id, post_id) REFERENCES harvest_posts(container_id, id) ON DELETE CASCADE
);

-- A failed concurrent build can leave an invalid index behind.
DROP INDEX CONCURRENTLY IF EXISTS ix_harvest_posts_search_terms;
CREATE INDEX CONCURRENTLY ix_harvest_posts_search_terms ON harvest_posts USING gin (harvest_search_terms(base))
    WHERE state = 'live' AND merged_into IS NULL AND purged_at IS NULL;
