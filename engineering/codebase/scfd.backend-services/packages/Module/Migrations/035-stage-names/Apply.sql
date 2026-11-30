-- lint-allow: expand-only a value move: the stored stage kinds change their names, and old code reads none of the new ones
-- 035-stage-names: the three pipeline stages take their settled names (developer, 2026-11-30): discover is
-- post_preview_capture, harvest is post_follow_up_capture and process is post_content_processing. The kind of a
-- schedule row and of a run holds the new value, and so does the kind a queued or running run froze at queue time
-- (docs: packages/Module/Migrations/migrations.md § Schema).
--
--   - the two kind checks come off first and go back on with the new values, NOT VALID and then validated
--   - runs.frozen keeps the run's own kind, each schedule row's kind and the keys of the adapter's step plans in the
--     camelCase wire form (postPreviewCapture), so those tokens move in the document text
--   - only old values change, so a rerun finds nothing left to do

ALTER TABLE scfd.schedules DROP CONSTRAINT ck_schedules_kind;
ALTER TABLE scfd.runs DROP CONSTRAINT ck_runs_kind;

UPDATE scfd.schedules
SET kind = CASE kind WHEN 'discover' THEN 'post_preview_capture' WHEN 'harvest' THEN 'post_follow_up_capture' ELSE 'post_content_processing' END
WHERE kind IN ('discover', 'harvest', 'process');

UPDATE scfd.runs
SET kind = CASE kind WHEN 'discover' THEN 'post_preview_capture' WHEN 'harvest' THEN 'post_follow_up_capture' ELSE 'post_content_processing' END
WHERE kind IN ('discover', 'harvest', 'process');

UPDATE scfd.runs
SET frozen = regexp_replace(regexp_replace(regexp_replace(regexp_replace(regexp_replace(regexp_replace(frozen::text,
        '"kind": "discover"', '"kind": "postPreviewCapture"', 'g'),
        '"kind": "harvest"', '"kind": "postFollowUpCapture"', 'g'),
        '"kind": "process"', '"kind": "postContentProcessing"', 'g'),
        '"discover": \[', '"postPreviewCapture": [', 'g'),
        '"harvest": \[', '"postFollowUpCapture": [', 'g'),
        '"process": \[', '"postContentProcessing": [', 'g')::jsonb
WHERE frozen::text ~ '"kind": "(discover|harvest|process)"|"(discover|harvest|process)": \[';

ALTER TABLE scfd.schedules
    ADD CONSTRAINT ck_schedules_kind
        CHECK (kind IN ('capture','post_preview_capture','refresh','check','metrics','post_follow_up_capture','post_content_processing')) NOT VALID;
ALTER TABLE scfd.runs
    ADD CONSTRAINT ck_runs_kind
        CHECK (kind IN ('capture','post_preview_capture','refresh','sweep','check','metrics','link','intake','post_follow_up_capture','post_content_processing')) NOT VALID;
ALTER TABLE scfd.schedules VALIDATE CONSTRAINT ck_schedules_kind;
ALTER TABLE scfd.runs VALIDATE CONSTRAINT ck_runs_kind;
