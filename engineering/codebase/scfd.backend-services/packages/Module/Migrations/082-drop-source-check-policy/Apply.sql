-- lint-allow: expand-only a cut-over with no external users: the release that runs it neither reads nor writes the column
-- 082-drop-source-check-policy: drops scfd.post_sources.check_policy_id and its foreign key to scfd.check_policies. A post
-- source no longer names a check policy (decided 2026-12-09): a link takes its check capability from the check schedule its
-- source's pipelines declare. `scfd.check_policies` stays, for the re-check contract that replaces it.

ALTER TABLE scfd.post_sources DROP CONSTRAINT IF EXISTS fk_sources_check_policy;
ALTER TABLE scfd.post_sources DROP COLUMN IF EXISTS check_policy_id;
