DROP TABLE IF EXISTS scfd.processing_results;
DROP TABLE IF EXISTS scfd.link_readings;
DROP TABLE IF EXISTS scfd.captures;
DROP FUNCTION IF EXISTS scfd.ensure_capture_partitions(integer, timestamptz);
