CREATE TABLE IF NOT EXISTS harvest_search_snapshots (
    id             uuid PRIMARY KEY,
    container_id   uuid NOT NULL REFERENCES harvest_containers(id) ON DELETE CASCADE,
    tenant_id      uuid NULL,
    expires_at     timestamptz NOT NULL,
    criteria       jsonb NOT NULL,
    method         jsonb NOT NULL,
    candidate_limit_reached boolean NOT NULL,
    page_size      integer NOT NULL CHECK (page_size BETWEEN 1 AND 500)
);

CREATE INDEX IF NOT EXISTS ix_harvest_search_snapshots_expiry ON harvest_search_snapshots (expires_at);

CREATE TABLE IF NOT EXISTS harvest_search_matches (
    search_id      uuid NOT NULL REFERENCES harvest_search_snapshots(id) ON DELETE CASCADE,
    position       integer NOT NULL CHECK (position > 0),
    post_id        uuid NOT NULL,
    link_id        uuid NOT NULL,
    revision       integer NOT NULL,
    closeness      double precision NOT NULL CHECK (closeness BETWEEN 0 AND 1),
    PRIMARY KEY (search_id, position)
);
