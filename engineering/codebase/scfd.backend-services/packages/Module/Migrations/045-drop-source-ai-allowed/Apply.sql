-- lint-allow: expand-only a cut-over with no external users: the release that runs it neither reads nor writes the column
-- 045-drop-source-ai-allowed: drops scfd.sources.ai_allowed. Nothing has read it since 016: model_processing holds the
-- mode, and aiAllowed on the wire is that mode not being 'off'.

ALTER TABLE scfd.sources DROP COLUMN IF EXISTS ai_allowed;
