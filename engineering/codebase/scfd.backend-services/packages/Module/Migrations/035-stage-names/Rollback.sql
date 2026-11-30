-- Gives the stored stage kinds the names 035 replaced: discover, harvest and process, in the kind checks, the schedule
-- and run rows and the kind a run froze.

ALTER TABLE scfd.schedules DROP CONSTRAINT ck_schedules_kind;
ALTER TABLE scfd.runs DROP CONSTRAINT ck_runs_kind;

UPDATE scfd.schedules
SET kind = CASE kind WHEN 'post_preview_capture' THEN 'discover' WHEN 'post_follow_up_capture' THEN 'harvest' ELSE 'process' END
WHERE kind IN ('post_preview_capture', 'post_follow_up_capture', 'post_content_processing');

UPDATE scfd.runs
SET kind = CASE kind WHEN 'post_preview_capture' THEN 'discover' WHEN 'post_follow_up_capture' THEN 'harvest' ELSE 'process' END
WHERE kind IN ('post_preview_capture', 'post_follow_up_capture', 'post_content_processing');

UPDATE scfd.runs
SET frozen = regexp_replace(regexp_replace(regexp_replace(regexp_replace(regexp_replace(regexp_replace(frozen::text,
        '"kind": "postPreviewCapture"', '"kind": "discover"', 'g'),
        '"kind": "postFollowUpCapture"', '"kind": "harvest"', 'g'),
        '"kind": "postContentProcessing"', '"kind": "process"', 'g'),
        '"postPreviewCapture": \[', '"discover": [', 'g'),
        '"postFollowUpCapture": \[', '"harvest": [', 'g'),
        '"postContentProcessing": \[', '"process": [', 'g')::jsonb
WHERE frozen::text ~ '"kind": "post(PreviewCapture|FollowUpCapture|ContentProcessing)"|"post(PreviewCapture|FollowUpCapture|ContentProcessing)": \[';

ALTER TABLE scfd.schedules
    ADD CONSTRAINT ck_schedules_kind
        CHECK (kind IN ('capture','discover','refresh','check','metrics','harvest','process')) NOT VALID;
ALTER TABLE scfd.runs
    ADD CONSTRAINT ck_runs_kind
        CHECK (kind IN ('capture','discover','refresh','sweep','check','metrics','link','intake','harvest','process')) NOT VALID;
ALTER TABLE scfd.schedules VALIDATE CONSTRAINT ck_schedules_kind;
ALTER TABLE scfd.runs VALIDATE CONSTRAINT ck_runs_kind;
