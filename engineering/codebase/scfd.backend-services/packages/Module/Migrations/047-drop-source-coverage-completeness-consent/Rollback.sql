-- Adds the columns back with their checks. The values they held are gone, so every source reads as 'whole' (which
-- refuses no pipeline), completeness 'none' (which proves no absence) and consent 'none'.

ALTER TABLE scfd.sources
    ADD COLUMN IF NOT EXISTS coverage text NOT NULL DEFAULT 'whole'
        CONSTRAINT ck_sources_coverage CHECK (coverage IN ('whole', 'filtered', 'single')),
    ADD COLUMN IF NOT EXISTS completeness text NOT NULL DEFAULT 'none'
        CONSTRAINT ck_sources_completeness CHECK (completeness IN ('complete', 'window', 'none')),
    ADD COLUMN IF NOT EXISTS consent_basis text NOT NULL DEFAULT 'none'
        CONSTRAINT ck_sources_consent CHECK (consent_basis IN ('owner', 'submitter', 'none'));

-- coverage and completeness had no default.
ALTER TABLE scfd.sources
    ALTER COLUMN coverage DROP DEFAULT,
    ALTER COLUMN completeness DROP DEFAULT;
