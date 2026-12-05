-- 053-source-string-bounds: bounds the source layer's strings. The registration rules refuse a longer value first, and
-- catalog_key takes the bound ck_catalog_sources_key sets on the same key. A rerun changes nothing.
-- lint-allow: alter-column-type post_sources and post_publishers hold tens of rows, so the rewrite blocks their writes for no noticeable time
-- lint-allow: expand-only a cut-over with no external users: no stored value is longer than its new bound
ALTER TABLE scfd.post_sources
    ALTER COLUMN handle TYPE varchar(255),
    ALTER COLUMN display_name TYPE varchar(200),
    ALTER COLUMN catalog_key TYPE varchar(200);

ALTER TABLE scfd.post_publishers
    ALTER COLUMN name TYPE varchar(200),
    ALTER COLUMN description TYPE varchar(1000);
