-- 114-drop-source-pause rollback: `content_source_status` takes the label `paused` back.
--   - no source returns to it, and the pipelines 114 paused stay paused, so the release before 114 collects nothing more either
--   - an operator resumes each pipeline

ALTER TYPE scfd.content_source_status ADD VALUE IF NOT EXISTS 'paused' BEFORE 'unavailable';
