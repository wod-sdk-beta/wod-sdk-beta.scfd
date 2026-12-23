-- The names stand in scfd.subjects; older code scores every subject.
-- lint-allow: expand-only removes the trigger Apply added; it holds no data
DROP TRIGGER IF EXISTS trg_subjects_write_names ON scfd.subjects;
-- lint-allow: expand-only removes the function Apply added; it holds no data
DROP FUNCTION IF EXISTS scfd.write_subject_names();
DROP TABLE IF EXISTS scfd.subject_names;
