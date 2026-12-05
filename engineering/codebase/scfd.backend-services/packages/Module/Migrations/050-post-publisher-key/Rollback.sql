-- Drops the publisher keys and their index. A declared key is lost; a later apply fills every publisher again.
ALTER TABLE IF EXISTS scfd.post_publishers DROP COLUMN IF EXISTS key;
