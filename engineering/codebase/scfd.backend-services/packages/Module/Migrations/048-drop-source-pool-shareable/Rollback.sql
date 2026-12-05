-- Adds the column back. What it held is gone: the rows that stand read false, since the older provisioners refuse a
-- shared source of theirs, and a new row defaults to true as before.

ALTER TABLE scfd.sources ADD COLUMN IF NOT EXISTS pool_shareable boolean NOT NULL DEFAULT false;
ALTER TABLE scfd.sources ALTER COLUMN pool_shareable SET DEFAULT true;
