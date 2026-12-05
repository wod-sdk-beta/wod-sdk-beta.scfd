-- Drops the index; a scrub batch reads through ix_captures_expiry again.
DROP INDEX IF EXISTS scfd.ix_captures_body_expiry;
