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

-- A publisher's texts in other languages, as its package declares them. The English one stays in the row above.
CREATE TABLE IF NOT EXISTS scfd.content_publisher_texts (
    content_publisher_id uuid          NOT NULL,
    language             varchar(16)   NOT NULL,
    description          varchar(1000) NOT NULL,

    CONSTRAINT pk_content_publisher_texts PRIMARY KEY (content_publisher_id, language),
    CONSTRAINT fk_content_publisher_texts_content_publisher
        FOREIGN KEY (content_publisher_id) REFERENCES scfd.content_publishers (id) ON DELETE CASCADE,
    CONSTRAINT ck_content_publisher_texts_language CHECK (language ~ '^[a-z]{2,3}(-[A-Z][a-z]{3})?(-[A-Z]{2})?$'),
    CONSTRAINT ck_content_publisher_texts_description CHECK (btrim(description) <> '')
);
