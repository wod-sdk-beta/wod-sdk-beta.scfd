-- Older code keeps no kind, so a running pause loses it.
ALTER TABLE scfd.host_state DROP COLUMN IF EXISTS pause_challenge_type;
