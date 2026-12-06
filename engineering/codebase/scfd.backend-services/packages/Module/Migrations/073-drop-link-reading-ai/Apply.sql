-- lint-allow: expand-only a cut-over with no external users: no release reads or writes the column
-- 073-drop-link-reading-ai: drops scfd.link_readings.ai. The baseline made it and no code wrote or read it.

ALTER TABLE scfd.link_readings DROP COLUMN IF EXISTS ai;
