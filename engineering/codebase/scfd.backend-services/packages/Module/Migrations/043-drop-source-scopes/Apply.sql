-- lint-allow: expand-only no release reads or writes scfd.source_scopes, so no running code can miss the table
-- 043-drop-source-scopes: drops the unused table of the host and path patterns a source owns; nothing routes links by it.

DROP TABLE IF EXISTS scfd.source_scopes;
