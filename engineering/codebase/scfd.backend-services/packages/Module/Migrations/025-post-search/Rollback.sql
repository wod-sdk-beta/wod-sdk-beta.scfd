DROP TABLE harvest_post_embeddings;
DROP INDEX ix_harvest_posts_search_terms;
DROP FUNCTION harvest_search_terms(jsonb);
DROP FUNCTION harvest_search_text(jsonb, text);
DROP FUNCTION harvest_search_metadata(jsonb);
