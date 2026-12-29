-- @contract since=v0.4.32
-- lint-allow: expand-only a cut-over with no external users: the release that runs it neither writes nor reads the column
-- 116-drop-enumeration-complete: a run's "listed everything" flag was written and never read, so it goes
-- (docs: packages/Module/Migrations/migrations.md § Schema).
ALTER TABLE scfd.runs DROP COLUMN IF EXISTS is_enumeration_complete;
