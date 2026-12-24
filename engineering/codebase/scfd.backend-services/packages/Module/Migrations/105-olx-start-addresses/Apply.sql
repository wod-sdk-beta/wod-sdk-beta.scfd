-- 105-olx-start-addresses: OLX's robots.txt disallows a query with `search[` (read 2026-12-23), so a pipeline that starts at
-- a catalog address with the newest-first parameter alone takes the plain address
-- (docs: packages/Module/Migrations/migrations.md § Schema).
--   - `scope` and `scope_key` change; the id, plan, schedules, links and history stay
--   - an address with any other parameter stays, and so does one whose plain address another pipeline of the source holds
--   - `start_address_rewrites` records each change, so the rollback reverts only those
--   - unfinished work on such an address or a later page of it moves too: one refused read pauses OLX's lane for every pipeline
-- A rerun finds nothing left to move and keeps the records.

CREATE TABLE IF NOT EXISTS scfd.start_address_rewrites (
    pipeline_id   uuid NOT NULL,
    old_url       text NOT NULL,
    old_scope_key text NOT NULL,
    new_scope_key text NOT NULL,
    CONSTRAINT pk_start_address_rewrites PRIMARY KEY (pipeline_id)
);

-- A scope key is the escaped address, so it ends its path at the first %3F; an & in it starts a scope parameter.
WITH plain AS (
    SELECT p.id, p.content_source_id, p.target_key, p.created_at, p.scope ->> 'url' AS old_url, p.scope_key AS old_scope_key,
           split_part(p.scope_key, '%3F', 1) AS new_scope_key
    FROM scfd.pipelines p
    JOIN scfd.content_sources s ON s.id = p.content_source_id
    WHERE s.platform_instance_type = 'other' AND s.url ~* '^https?://(www\.)?olx\.uz(/|$)'
        AND p.scope ->> 'url' ~* '^https://(www\.)?olx\.uz/[^?#]*\?search(\[|%5B)order(\]|%5D)=created_at(:|%3A)desc$'
        AND strpos(p.scope_key, '&') = 0
), candidates AS (
    SELECT plain.*, row_number() OVER (PARTITION BY content_source_id, new_scope_key
        ORDER BY target_key IS NULL, created_at, id) AS position
    FROM plain
    WHERE NOT EXISTS (SELECT 1 FROM scfd.pipelines taken
        WHERE taken.content_source_id = plain.content_source_id AND taken.scope_key = plain.new_scope_key)
), changed AS (
    UPDATE scfd.pipelines p
    SET scope = jsonb_set(p.scope, '{url}', to_jsonb(split_part(c.old_url, '?', 1))), scope_key = c.new_scope_key
    FROM candidates c
    WHERE p.id = c.id AND c.position = 1
    RETURNING p.id, c.old_url, c.old_scope_key, c.new_scope_key
)
INSERT INTO scfd.start_address_rewrites (pipeline_id, old_url, old_scope_key, new_scope_key)
SELECT id, old_url, old_scope_key, new_scope_key FROM changed
ON CONFLICT DO NOTHING;

-- One item of a run and step holds a target: an extra one is closed, as left queued robots.txt would refuse it and pause the lane.
WITH unfinished AS (
    SELECT w.id, w.run_id, w.step, w.state, w.created_at,
           regexp_replace(regexp_replace(w.target, '\?search[^&]*&', '?'), '\?search[^&]*$', '') AS plain
    FROM scfd.work_item w
    JOIN scfd.pipelines p ON p.id = w.pipeline_id
    JOIN scfd.content_sources s ON s.id = p.content_source_id
    WHERE w.state IN ('queued', 'running')
        AND s.platform_instance_type = 'other' AND s.url ~* '^https?://(www\.)?olx\.uz(/|$)'
        AND w.target ~* '^https://(www\.)?olx\.uz/[^?#]*\?search(\[|%5B)order(\]|%5D)=created_at(:|%3A)desc(&page=[0-9]+)?$'
), ranked AS (
    SELECT u.id, u.plain,
           row_number() OVER (PARTITION BY u.run_id, u.step, u.plain ORDER BY u.state = 'running' DESC, u.created_at, u.id) = 1
               AND NOT EXISTS (SELECT 1 FROM scfd.work_item taken
                   WHERE taken.run_id = u.run_id AND taken.step = u.step AND taken.target = u.plain) AS is_moving
    FROM unfinished u
)
UPDATE scfd.work_item w
SET target = CASE WHEN r.is_moving THEN r.plain ELSE w.target END,
    state = CASE WHEN r.is_moving THEN w.state ELSE 'blocked' END,
    finished_at = CASE WHEN r.is_moving THEN w.finished_at ELSE now() END,
    last_error = CASE WHEN r.is_moving THEN w.last_error ELSE 'The run already holds the plain address.' END,
    lease_owner = CASE WHEN r.is_moving THEN w.lease_owner END,
    lease_until = CASE WHEN r.is_moving THEN w.lease_until END
FROM ranked r
WHERE w.id = r.id;

-- A run that closing left without work has no item whose end would finish it, and an unfinished run holds its pipeline.
UPDATE scfd.runs r
SET status = CASE WHEN r.failed > 0 THEN 'partial' ELSE 'completed' END,
    completion_reason_type = coalesce(r.completion_reason_type, CASE WHEN r.failed > 0 THEN 'detail_failures' ELSE 'exhausted' END),
    started_at = coalesce(r.started_at, now()), finished_at = now()
WHERE r.status IN ('queued', 'running', 'paused')
    AND EXISTS (SELECT 1 FROM scfd.work_item w
        WHERE w.run_id = r.id AND w.state = 'blocked' AND w.last_error = 'The run already holds the plain address.')
    AND NOT EXISTS (SELECT 1 FROM scfd.work_item w WHERE w.run_id = r.id AND w.state IN ('queued', 'running'));
