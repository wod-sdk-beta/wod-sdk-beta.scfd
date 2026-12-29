-- 001-access: who may call SCFD. The set's first file also makes its schema and the extension its text index needs.
CREATE EXTENSION IF NOT EXISTS pg_trgm;

CREATE SCHEMA IF NOT EXISTS scfd;

-- A consuming service: it owns keys and subscriptions.
CREATE TABLE IF NOT EXISTS scfd.tenants (
    id                              uuid        NOT NULL,
    slug                            text        NOT NULL,
    name                            text        NOT NULL,
    status                          text        NOT NULL DEFAULT 'active',
    is_platform_credentials_allowed boolean     NOT NULL DEFAULT false,
    created_at                      timestamptz NOT NULL,

    CONSTRAINT pk_tenants PRIMARY KEY (id),
    CONSTRAINT ux_tenants_slug UNIQUE (slug),
    CONSTRAINT ck_tenants_status CHECK (status IN ('active', 'suspended'))
);

-- A tenant's API keys: the SHA-256 of the secret and a display prefix; the secret is never stored.
CREATE TABLE IF NOT EXISTS scfd.api_keys (
    id           uuid        NOT NULL,
    tenant_id    uuid        NOT NULL,
    rotated_from uuid        NULL,
    name         text        NOT NULL,
    prefix       text        NOT NULL,
    hash         text        NOT NULL,
    scopes       text[]      NOT NULL DEFAULT '{}',
    created_at   timestamptz NOT NULL,
    expires_at   timestamptz NULL,
    last_used_at timestamptz NULL,
    revoked_at   timestamptz NULL,

    CONSTRAINT pk_api_keys PRIMARY KEY (id),
    CONSTRAINT ux_api_keys_hash UNIQUE (hash),
    CONSTRAINT fk_api_keys_tenant FOREIGN KEY (tenant_id) REFERENCES scfd.tenants (id),
    CONSTRAINT fk_api_keys_rotated_from FOREIGN KEY (rotated_from) REFERENCES scfd.api_keys (id)
);

CREATE INDEX IF NOT EXISTS ix_api_keys_tenant ON scfd.api_keys (tenant_id, created_at);
