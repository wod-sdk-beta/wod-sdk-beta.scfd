-- 002-content-publishers: who publishes what SCFD reads.
CREATE TABLE IF NOT EXISTS scfd.content_publishers (
    id           uuid          NOT NULL,
    key          varchar(64)   NOT NULL,
    name         varchar(200)  NOT NULL,
    description  varchar(1000) NOT NULL,
    logo_file_id uuid          NOT NULL,
    created_at   timestamptz   NOT NULL,
    updated_at   timestamptz   NOT NULL,

    CONSTRAINT pk_content_publishers PRIMARY KEY (id),
    -- A source refers to the pair, so its copy of the key follows the publisher's.
    CONSTRAINT ux_content_publishers_id_key UNIQUE (id, key),
    CONSTRAINT ck_content_publishers_key CHECK (key ~ '^[a-z0-9]+(_[a-z0-9]+)*$'),
    CONSTRAINT ck_content_publishers_name CHECK (btrim(name) <> ''),
    CONSTRAINT ck_content_publishers_description CHECK (btrim(description) <> '')
);

CREATE UNIQUE INDEX IF NOT EXISTS ux_content_publishers_key ON scfd.content_publishers (key);
CREATE UNIQUE INDEX IF NOT EXISTS ux_content_publishers_name ON scfd.content_publishers (lower(name));
