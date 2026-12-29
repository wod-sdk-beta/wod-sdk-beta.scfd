-- Gives the column back; what it held is not kept, so every run reads false.
ALTER TABLE scfd.runs ADD COLUMN IF NOT EXISTS is_enumeration_complete boolean NOT NULL DEFAULT false;
