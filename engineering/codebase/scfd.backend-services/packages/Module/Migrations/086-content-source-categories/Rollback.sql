-- 086-content-source-categories rollback: drops scfd.content_source_categories with its constraints. The rows go with it;
-- a host that composes a source's categories writes them again.

DROP TABLE IF EXISTS scfd.content_source_categories;
