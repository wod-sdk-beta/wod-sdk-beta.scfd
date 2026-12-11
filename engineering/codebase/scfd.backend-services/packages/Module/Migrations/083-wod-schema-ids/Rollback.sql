-- A no-op: 083 rewrote the stored wow2.* schema ids to wod.*, and nothing in the database tells a rewritten value from one the
-- code wrote as wod.* itself, so no rollback can put back only the rows 083 changed. The release before 083 already reads and
-- writes the wod.* ids (renamed in code on 2026-12-10, d5bf6e59), so the rows stay valid for it.
SELECT 1;
