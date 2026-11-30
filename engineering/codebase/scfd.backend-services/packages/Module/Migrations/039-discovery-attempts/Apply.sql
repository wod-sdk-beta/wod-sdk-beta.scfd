-- 039-discovery-attempts: a discovery counts its failed detail fetches in a row. Each failure waits 5 min × 2^(n-1), capped
-- at 24 h, and the 8th parks the discovery: it stays 'failed' with next_detail_at 'infinity', so no Post FollowUp Capture
-- seeds it, until a catalog shows its listing changed. A capture or a gone finding resets the count (docs:
-- packages/Module/Migrations/migrations.md § Schema). Existing failed rows start at 0. A constant default adds the column
-- without rewriting the table.
ALTER TABLE scfd.discoveries
    ADD COLUMN IF NOT EXISTS detail_attempts integer NOT NULL DEFAULT 0;
