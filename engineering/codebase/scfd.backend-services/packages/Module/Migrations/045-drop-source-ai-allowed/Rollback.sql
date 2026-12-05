-- Adds the column back as the code kept it: true only for an 'auto' source.

ALTER TABLE scfd.sources ADD COLUMN IF NOT EXISTS ai_allowed boolean NOT NULL DEFAULT true;
UPDATE scfd.sources SET ai_allowed = (model_processing = 'auto') WHERE ai_allowed IS DISTINCT FROM (model_processing = 'auto');
