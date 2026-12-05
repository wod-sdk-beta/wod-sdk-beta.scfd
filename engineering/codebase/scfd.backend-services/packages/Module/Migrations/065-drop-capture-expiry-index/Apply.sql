-- lint-allow: expand-only a drop of an index no query uses; the scrub reads through ix_captures_body_expiry, so no release loses a read
-- 065-drop-capture-expiry-index: ix_captures_expiry served the scrub alone, which reads ix_captures_body_expiry since 064.
-- scfd.captures is partitioned, so the drop cannot be concurrent; it takes the index off every partition at once.
DROP INDEX IF EXISTS scfd.ix_captures_expiry;
