-- Re-creates scfd.source_scopes as 042 left it, empty: no code wrote a row.

CREATE TABLE IF NOT EXISTS scfd.source_scopes (
    id          uuid        NOT NULL,
    source_id   uuid        NOT NULL,
    host        text        NOT NULL,
    path_prefix text        NOT NULL DEFAULT '/',
    created_at  timestamptz NOT NULL,
    CONSTRAINT pk_source_scopes PRIMARY KEY (id),
    CONSTRAINT ux_source_scopes UNIQUE (source_id, host, path_prefix),
    CONSTRAINT fk_source_scopes_source FOREIGN KEY (source_id) REFERENCES scfd.sources (id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS ix_source_scopes_route ON scfd.source_scopes (host, path_prefix text_pattern_ops);
