-- UUID v7 reserves the first 48 bits for Unix milliseconds and the high nibble of the next byte for its version.
-- PostgreSQL 16 supplies the random bytes and RFC variant through gen_random_uuid().
CREATE OR REPLACE FUNCTION scfd.new_uuid_v7()
RETURNS uuid
LANGUAGE plpgsql
VOLATILE
AS $$
DECLARE
    bytes bytea := uuid_send(gen_random_uuid());
    milliseconds bigint := floor(extract(epoch FROM clock_timestamp()) * 1000);
BEGIN
    bytes := overlay(bytes PLACING substring(int8send(milliseconds) FROM 3) FROM 1 FOR 6);
    bytes := set_byte(bytes, 6, (get_byte(bytes, 6) & 15) | 112);
    RETURN encode(bytes, 'hex')::uuid;
END
$$;
