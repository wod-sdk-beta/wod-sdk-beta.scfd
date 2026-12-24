-- lint-allow: published-tables every reference stays in the same SCFD set, which keeps history in public and its tables in scfd since 032
-- 093-post-link-pipelines: which pipelines found a link (docs: packages/Module/Delivery/delivery.md § Which pipeline found a post).
-- Several pipelines may read one source, so a link's source does not say whose post it is. A pipeline subscription receives
-- a post when its pipeline has a row here for one of the post's links, or when its log already holds the post.
-- Stored links are filled from what earlier runs left behind, each step adding what the ones before did not know:
--   - a capture made by a run that finds links, not by a check or a refresh, which read every link of the source
--   - a results page that listed the link, through its discovery
--   - a finding run that read the link unchanged, which left a check row and no capture
--   - a source with one pipeline: all its links; an imported link no step above filled: every pipeline of its source
-- A link is imported when a capture of it was saved without a run, or no run captured it: a refresh or a check since changes
-- neither. is_imported marks such a row: the link also belongs to a pipeline declared later, until a run finds it.
-- A pipeline that found a link and left none of these is not known. Its next run that finds the link adds the row.
-- A rerun finds the rows there and changes nothing. The foreign keys come last: they stop every writer of post_links and
-- pipelines until the commit, and checking the filled table once is faster than checking each row.

CREATE TABLE IF NOT EXISTS scfd.post_link_pipelines (
    link_id       uuid         NOT NULL,
    pipeline_id   uuid         NOT NULL,
    first_seen_at timestamptz  NOT NULL,
    is_imported   boolean      NOT NULL DEFAULT false,
    CONSTRAINT pk_post_link_pipelines PRIMARY KEY (link_id, pipeline_id)
);

INSERT INTO scfd.post_link_pipelines (link_id, pipeline_id, first_seen_at)
SELECT found.link_id, found.pipeline_id, min(found.at)
FROM (
    SELECT c.link_id, r.pipeline_id, c.captured_at AS at
    FROM scfd.captures c JOIN scfd.runs r ON r.id = c.run_id
    WHERE r.type IN ('capture', 'post_preview_capture', 'post_follow_up_capture', 'sweep', 'link', 'intake')
    UNION ALL
    SELECT d.link_id, s.pipeline_id, s.last_seen_at
    FROM scfd.discoveries d JOIN scfd.discovery_scopes s ON s.discovery_id = d.id
    WHERE d.link_id IS NOT NULL
    UNION ALL
    SELECT k.link_id, r.pipeline_id, k.checked_at
    FROM scfd.link_check_log k JOIN scfd.runs r ON r.id = k.run_id
    WHERE k.outcome = 'Present' AND r.type IN ('capture', 'post_preview_capture', 'post_follow_up_capture', 'sweep', 'link', 'intake')
) found
JOIN scfd.post_links l ON l.id = found.link_id
GROUP BY found.link_id, found.pipeline_id
ON CONFLICT (link_id, pipeline_id) DO NOTHING;

INSERT INTO scfd.post_link_pipelines (link_id, pipeline_id, first_seen_at, is_imported)
SELECT l.id, p.id, l.first_seen_at, (EXISTS (SELECT 1 FROM scfd.captures c WHERE c.link_id = l.id AND c.run_id IS NULL)
    OR NOT EXISTS (SELECT 1 FROM scfd.captures c WHERE c.link_id = l.id AND c.run_id IS NOT NULL))
FROM scfd.post_links l JOIN scfd.pipelines p ON p.content_source_id = l.content_source_id
WHERE NOT EXISTS (SELECT 1 FROM scfd.pipelines other WHERE other.content_source_id = p.content_source_id AND other.id <> p.id)
ON CONFLICT (link_id, pipeline_id) DO NOTHING;

INSERT INTO scfd.post_link_pipelines (link_id, pipeline_id, first_seen_at, is_imported)
SELECT l.id, p.id, l.first_seen_at, true
FROM scfd.post_links l JOIN scfd.pipelines p ON p.content_source_id = l.content_source_id
WHERE NOT EXISTS (SELECT 1 FROM scfd.post_link_pipelines f WHERE f.link_id = l.id)
  AND (EXISTS (SELECT 1 FROM scfd.captures c WHERE c.link_id = l.id AND c.run_id IS NULL)
    OR NOT EXISTS (SELECT 1 FROM scfd.captures c WHERE c.link_id = l.id AND c.run_id IS NOT NULL))
ON CONFLICT (link_id, pipeline_id) DO NOTHING;

CREATE INDEX IF NOT EXISTS ix_post_link_pipelines_pipeline ON scfd.post_link_pipelines (pipeline_id);

ALTER TABLE scfd.post_link_pipelines
    DROP CONSTRAINT IF EXISTS fk_post_link_pipelines_link,
    DROP CONSTRAINT IF EXISTS fk_post_link_pipelines_pipeline,
    ADD CONSTRAINT fk_post_link_pipelines_link FOREIGN KEY (link_id) REFERENCES scfd.post_links (id) ON DELETE CASCADE,
    ADD CONSTRAINT fk_post_link_pipelines_pipeline FOREIGN KEY (pipeline_id) REFERENCES scfd.pipelines (id) ON DELETE CASCADE;
