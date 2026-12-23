-- When an operator turned the schedule off; NULL for one that is on, never ran or went off by itself.
ALTER TABLE scfd.schedules ADD COLUMN IF NOT EXISTS turned_off_at timestamptz NULL;

-- A stored schedule that queued a run and is off, on a pipeline that did not go off by itself, was turned off by hand.
-- A save that turns a schedule off clears its next slot; the scheduler, which stops one whose cron or time zone it cannot
-- read, leaves that slot in place.
UPDATE scfd.schedules s SET turned_off_at = s.last_queued_at
FROM scfd.pipelines p
WHERE p.id = s.pipeline_id AND p.auto_off_at IS NULL
    AND NOT s.is_enabled AND s.last_queued_at IS NOT NULL AND s.next_due_at IS NULL AND s.turned_off_at IS NULL;
