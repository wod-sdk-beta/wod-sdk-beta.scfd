-- pg_trgm stays: other schemas of the database may use it.
DROP TABLE IF EXISTS scfd.api_keys;
DROP TABLE IF EXISTS scfd.tenants;
DROP SCHEMA IF EXISTS scfd;
