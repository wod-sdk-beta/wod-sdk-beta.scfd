-- lint-allow: constraint-not-valid the column is new and empty, so the foreign key checks no row
-- Adds the column back as it was, nullable and empty: the policy each source named is gone, and a source with none reads as
-- the old default (full capability for its new links). The foreign key returns under its old name.

ALTER TABLE scfd.post_sources ADD COLUMN IF NOT EXISTS check_policy_id uuid NULL;

DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_constraint
                   WHERE conrelid = 'scfd.post_sources'::regclass AND conname = 'fk_sources_check_policy') THEN
        ALTER TABLE scfd.post_sources
            ADD CONSTRAINT fk_sources_check_policy FOREIGN KEY (check_policy_id) REFERENCES scfd.check_policies (id);
    END IF;
END
$$;
