-- lint-allow: expand-only removes the UUID generator added for source asset rows
DROP FUNCTION IF EXISTS scfd.new_uuid_v7();
