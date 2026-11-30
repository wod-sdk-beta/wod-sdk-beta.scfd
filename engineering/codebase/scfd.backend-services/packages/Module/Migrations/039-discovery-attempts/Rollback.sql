-- Older code retries a failed detail every 5 min and never parks one: a parked discovery comes due again in 5 min, and the
-- counts are forgotten, never the discoveries.
UPDATE scfd.discoveries SET next_detail_at = now() + interval '5 minutes'
WHERE detail_state = 'failed' AND next_detail_at = 'infinity';
ALTER TABLE scfd.discoveries
    DROP COLUMN IF EXISTS detail_attempts;
