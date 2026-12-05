-- 063-capture-retention: capture bodies are kept 60 days.
-- A policy that keeps bodies longer than 60 days, or with no limit, takes 60. A shorter limit stands (meta's 30 days),
-- and so does a policy that keeps no body. Every capture under a 60-day policy then expires 60 days after it was taken;
-- the engine worker's scrub clears the bodies that are past that time.
UPDATE scfd.retention_policies
SET raw_ttl = interval '60 days'
WHERE raw_ttl IS NULL OR raw_ttl > interval '60 days';

UPDATE scfd.retention_policies
SET description = 'web, listings, feeds: raw bodies 60 days after capture; media originals 90 days after gone'
WHERE key = 'standard';

UPDATE scfd.retention_policies
SET description = 'consented submissions: until withdrawal, raw bodies 60 days after capture'
WHERE key = 'intake';

UPDATE scfd.captures capture
SET expires_at = capture.captured_at + policy.raw_ttl
FROM scfd.retention_policies policy
WHERE policy.key = capture.retention_class
  AND policy.raw_ttl = interval '60 days'
  AND capture.scrubbed_at IS NULL
  AND capture.expires_at IS DISTINCT FROM capture.captured_at + policy.raw_ttl;
