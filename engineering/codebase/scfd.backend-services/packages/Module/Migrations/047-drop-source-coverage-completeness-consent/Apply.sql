-- lint-allow: expand-only a cut-over with no external users: the release that runs it neither reads nor writes the columns
-- 047-drop-source-coverage-completeness-consent: drops scfd.sources.coverage, completeness and consent_basis, and their
-- checks with them. The one rule that read them, no whole-scope pipeline on a filtered source, went with coverage.

ALTER TABLE scfd.sources
    DROP COLUMN IF EXISTS coverage,
    DROP COLUMN IF EXISTS completeness,
    DROP COLUMN IF EXISTS consent_basis;
