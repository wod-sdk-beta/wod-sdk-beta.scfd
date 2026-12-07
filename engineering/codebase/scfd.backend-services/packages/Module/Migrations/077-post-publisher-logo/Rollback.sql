-- lint-allow: expand-only removes this migration's optional Files reference
ALTER TABLE scfd.post_publishers DROP COLUMN IF EXISTS logo_file_id;
