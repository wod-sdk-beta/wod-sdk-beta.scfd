-- 100-refusal-times: when a host last refused a listing, and when its lane read a listing's own page again after refusals.
-- A refusal after the lane read again is the listing's own and counts as a failed attempt. Stored rows start unknown,
-- so the next refusal of a listing counts nothing and only sets its time.
ALTER TABLE scfd.discoveries ADD COLUMN IF NOT EXISTS refused_at timestamptz NULL;
ALTER TABLE scfd.host_lane ADD COLUMN IF NOT EXISTS recovered_at timestamptz NULL;
