-- A publisher may be without an update time again. The times the apply filled stay.

ALTER TABLE scfd.post_publishers ALTER COLUMN updated_at DROP NOT NULL;
