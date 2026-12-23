-- Older code counts no refusal, so the two times are lost and the attempt counts stay.
ALTER TABLE scfd.discoveries DROP COLUMN IF EXISTS refused_at;
ALTER TABLE scfd.host_lane DROP COLUMN IF EXISTS recovered_at;
