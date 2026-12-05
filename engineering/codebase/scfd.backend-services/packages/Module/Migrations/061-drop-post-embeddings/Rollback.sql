-- Re-creates scfd.post_embeddings as 060 left it, empty: the vectors it held are gone.

CREATE TABLE IF NOT EXISTS scfd.post_embeddings (
    post_id      uuid   NOT NULL,
    model        text   NOT NULL,
    content_hash bytea  NOT NULL,
    embedding    real[] NOT NULL,
    CONSTRAINT post_embeddings_pkey PRIMARY KEY (post_id),
    CONSTRAINT post_embeddings_model_check CHECK (model <> ''),
    CONSTRAINT post_embeddings_content_hash_check CHECK (octet_length(content_hash) = 32),
    CONSTRAINT post_embeddings_embedding_check CHECK (array_ndims(embedding) = 1 AND cardinality(embedding) BETWEEN 1 AND 4096),
    CONSTRAINT post_embeddings_post_id_fkey FOREIGN KEY (post_id) REFERENCES scfd.posts (id) ON DELETE CASCADE
);
