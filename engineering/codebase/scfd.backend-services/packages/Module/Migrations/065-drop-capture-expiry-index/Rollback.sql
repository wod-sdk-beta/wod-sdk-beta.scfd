-- Builds the index again, as 001 made it and 033 named it; capture writes wait while it reads the table once.
CREATE INDEX IF NOT EXISTS ix_captures_expiry ON scfd.captures (expires_at) WHERE scrubbed_at IS NULL;
