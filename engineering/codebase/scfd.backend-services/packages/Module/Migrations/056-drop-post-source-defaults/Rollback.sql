-- Restores the column defaults and adds created_by back, empty.

ALTER TABLE scfd.post_sources
    ALTER COLUMN permission SET DEFAULT 'open',
    ALTER COLUMN robots_policy SET DEFAULT 'obey',
    ALTER COLUMN authority SET DEFAULT 50,
    ALTER COLUMN retention_class SET DEFAULT 'standard',
    ALTER COLUMN capability_policy SET DEFAULT '{}',
    ALTER COLUMN state SET DEFAULT 'active',
    ALTER COLUMN model_processing SET DEFAULT 'off';

ALTER TABLE scfd.post_sources ADD COLUMN IF NOT EXISTS created_by text NULL;
