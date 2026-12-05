-- lint-allow: expand-only embeddings are off and the release that runs this neither reads nor writes the table
-- 061-drop-post-embeddings: drops scfd.post_embeddings, the vector cache of post search, until search and RAG are
-- designed. The vectors are a cache over the posts, so nothing else is lost.

DROP TABLE IF EXISTS scfd.post_embeddings;
