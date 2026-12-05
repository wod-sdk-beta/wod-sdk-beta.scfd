-- lint-allow: expand-only a cut-over with no external users: the release that runs it writes updated_at on every publisher
-- 060-publisher-update-time-required: every publisher has an update time, which the module's save interceptor stamps on
-- an insert too. One without takes its creation time.

UPDATE scfd.post_publishers SET updated_at = created_at WHERE updated_at IS NULL;

ALTER TABLE scfd.post_publishers ALTER COLUMN updated_at SET NOT NULL;
