-- @contract since=v0.4.30
-- @no-transaction
-- 108-subject-name-index: names are matched through scfd.subject_names, so no statement reads a subject by its name_key
-- index, and every subject write kept it up.
DROP INDEX CONCURRENTLY IF EXISTS scfd.ix_subjects_name_key;
