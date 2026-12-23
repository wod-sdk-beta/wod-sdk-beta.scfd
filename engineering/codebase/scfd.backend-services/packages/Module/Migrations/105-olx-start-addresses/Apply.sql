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

UPDATE scfd.work_item w
SET target = regexp_replace(regexp_replace(w.target, '\?search[^&]*&', '?'), '\?search[^&]*$', '')
FROM scfd.pipelines p
JOIN scfd.content_sources s ON s.id = p.content_source_id
WHERE p.id = w.pipeline_id AND w.state IN ('queued', 'running')
    AND s.platform_instance_type = 'other' AND s.url ~* '^https?://(www\.)?olx\.uz(/|$)'
    AND w.target ~* '^https://(www\.)?olx\.uz/[^?#]*\?search(\[|%5B)order(\]|%5D)=created_at(:|%3A)desc(&page=[0-9]+)?$';
