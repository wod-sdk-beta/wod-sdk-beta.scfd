-- Architectural examples for SCFD 55c1fdc5. Run with psql -X -v ON_ERROR_STOP=1.
-- Temporary relations only. IDs are labels. These are reduced predicates, not a migration.
BEGIN;
SET LOCAL search_path = pg_temp, pg_catalog;
CREATE TEMP TABLE results (
    example text PRIMARY KEY,
    actual integer NOT NULL,
    expected integer NOT NULL,
    CHECK (actual = expected)
);

-- The unique index from 042 holds after the column rename in 090.
CREATE TEMP TABLE old_pipeline (
    source_id text, scope_key text, PRIMARY KEY (source_id, scope_key)
);
INSERT INTO old_pipeline VALUES ('olx', '*'), ('olx', '*') ON CONFLICT DO NOTHING;
INSERT INTO results SELECT '1. Distinct rows for two whole-source stages', count(*), 1 FROM old_pipeline;

-- SeedCatalogAsync in PostgresDiscoveryRepository, using @restart=false and entry B.
CREATE TEMP TABLE old_page (
    pipeline_id text, target_key text, entry_url text, completed_at timestamptz,
    PRIMARY KEY (pipeline_id, target_key)
);
INSERT INTO old_page VALUES ('preview', 'A/page2', 'A', NULL);
DELETE FROM old_page
WHERE pipeline_id = 'preview' AND (false OR entry_url <> 'B' OR NOT EXISTS (
    SELECT 1 FROM old_page WHERE pipeline_id = 'preview' AND entry_url = 'B' AND completed_at IS NULL));
INSERT INTO results SELECT '2. A pages left after starting B', count(*), 0 FROM old_page WHERE entry_url = 'A';

-- StoreListingAsync associates a listing with the producing pipeline.
CREATE TEMP TABLE old_membership (
    pipeline_id text, discovery_id int, catalog_url text,
    PRIMARY KEY (pipeline_id, discovery_id)
);
CREATE TEMP TABLE discovery (id int PRIMARY KEY, source_id text, detail_state text);
INSERT INTO discovery VALUES (1, 'olx', 'pending'), (2, 'olx', 'pending');
INSERT INTO old_membership VALUES ('preview', 1, 'A');
INSERT INTO old_membership VALUES ('preview', 1, 'B')
ON CONFLICT (pipeline_id, discovery_id) DO UPDATE SET catalog_url = excluded.catalog_url;
INSERT INTO results SELECT '3. Memberships for one listing under A and B', count(*), 1 FROM old_membership;
INSERT INTO results SELECT '4. Original A association left', count(*), 0 FROM old_membership WHERE catalog_url = 'A';

-- SeedDetailsAsync and HasAnyDueAsync join by the requesting pipeline.
-- Every candidate in this example is due, with no reservation.
INSERT INTO results
SELECT '5. Detail candidates under a separate follow-up ID', count(*), 0
FROM discovery d JOIN old_membership s ON s.discovery_id = d.id AND s.pipeline_id = 'follow-up'
WHERE d.source_id = 'olx' AND d.detail_state IN ('pending', 'failed');
INSERT INTO results
SELECT '6. Control with the same pipeline ID', count(*), 1
FROM discovery d JOIN old_membership s ON s.discovery_id = d.id AND s.pipeline_id = 'preview'
WHERE d.source_id = 'olx' AND d.detail_state IN ('pending', 'failed');

-- Proposed invariants. Real keys still need a source FK and a versioned route manifest.
CREATE TEMP TABLE progress (
    pipeline_id text, target_id text, revision int, route_id text, next_page text,
    PRIMARY KEY (pipeline_id, target_id, revision, route_id)
);
INSERT INTO progress VALUES ('preview', 'A', 1, 'rent', 'page2'), ('preview', 'B', 1, 'sale', 'page1');
DELETE FROM progress WHERE pipeline_id = 'preview' AND target_id = 'B' AND revision = 1 AND route_id = 'sale';
INSERT INTO results SELECT '7. A page survives B restart', count(*), 1 FROM progress WHERE target_id = 'A';
CREATE TEMP TABLE membership (target_id text, discovery_id int, PRIMARY KEY (target_id, discovery_id));
CREATE TEMP TABLE binding (pipeline_id text, target_id text, PRIMARY KEY (pipeline_id, target_id));
INSERT INTO membership VALUES ('A', 1), ('B', 1), ('C', 2);
INSERT INTO binding VALUES ('preview', 'A'), ('preview', 'B'), ('follow-up', 'A'), ('follow-up', 'B');
INSERT INTO results SELECT '8. Both A and B associations retained', count(*), 2 FROM membership WHERE discovery_id = 1;
CREATE TEMP VIEW due AS
SELECT d.id FROM discovery d
WHERE d.source_id = 'olx' AND d.detail_state IN ('pending', 'failed')
  AND EXISTS (
      SELECT 1 FROM membership m JOIN binding b ON b.target_id = m.target_id
      WHERE m.discovery_id = d.id AND b.pipeline_id = 'follow-up'
  );
INSERT INTO results SELECT '9. Shared item due once', count(*), 1 FROM due WHERE id = 1;
INSERT INTO results SELECT '10. C-only item outside follow-up', count(*), 0 FROM due WHERE id = 2;
SELECT current_setting('server_version') AS postgres;
SELECT * FROM results ORDER BY split_part(example, '.', 1)::int;
ROLLBACK;
