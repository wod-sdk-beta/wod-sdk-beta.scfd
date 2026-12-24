-- Older code scores the names of the subjects it has already picked, so it reads the same rows without the index.
CREATE INDEX IF NOT EXISTS ix_subjects_name_key ON scfd.subjects USING gin (name_key gin_trgm_ops);
