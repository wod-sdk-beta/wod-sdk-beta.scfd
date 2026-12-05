-- lint-allow: expand-only a cut-over with no external users: the release that runs it neither reads nor writes the column
-- 044-drop-source-external-ref: drops scfd.sources.external_ref. Setup wrote a reader or profile key there and nothing
-- read it back; a source is matched by its family and handle.

ALTER TABLE scfd.sources DROP COLUMN IF EXISTS external_ref;
