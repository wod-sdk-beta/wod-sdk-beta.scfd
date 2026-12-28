-- 113-host-pause-challenge-type: a host keeps the kind of check that started its pause, so a read that only meets the pause
-- names it. The text is the kind's member name, as host_lane.last_challenge_type holds it. Stored pauses start without one.
ALTER TABLE scfd.host_state ADD COLUMN IF NOT EXISTS pause_challenge_type text NULL;
