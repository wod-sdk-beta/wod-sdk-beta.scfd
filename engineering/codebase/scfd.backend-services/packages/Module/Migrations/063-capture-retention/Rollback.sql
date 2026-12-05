-- Restores the seeded limits and the expiry times they give. A body the scrub cleared stays cleared.
UPDATE scfd.retention_policies
SET raw_ttl = interval '365 days'
WHERE key IN ('standard', 'telegram');

UPDATE scfd.retention_policies
SET raw_ttl = NULL
WHERE key IN ('x', 'intake');

UPDATE scfd.retention_policies
SET description = 'web, listings, feeds: raw bodies a year after the last capture; media originals 90 days after gone'
WHERE key = 'standard';

UPDATE scfd.retention_policies
SET description = 'consented submissions: until withdrawal'
WHERE key = 'intake';

UPDATE scfd.captures capture
SET expires_at = capture.captured_at + policy.raw_ttl
FROM scfd.retention_policies policy
WHERE policy.key = capture.retention_class
  AND policy.key IN ('standard', 'telegram', 'x', 'intake')
  AND capture.scrubbed_at IS NULL;
