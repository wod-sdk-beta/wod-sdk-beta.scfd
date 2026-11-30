-- A no-op: 037 dropped the stored relevance verdicts, and nothing in the database can give them back, since a verdict
-- depended on the wanted pairs a host was configured with when the post was resolved. Older code reads a post without
-- `classification` as one with no verdict and ignores `eventKind`, and its next resolve of a post writes its verdict
-- again as a new revision.
SELECT 1;
