-- A publisher may be without a logo again. The logos the publishers hold stay.

ALTER TABLE scfd.post_publishers ALTER COLUMN logo_file_id DROP NOT NULL;
