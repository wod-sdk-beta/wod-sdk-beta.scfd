-- @no-transaction
-- 099-work-item-open-index: a claim takes the queue in its order and stops at the first item it can work on.
-- Rebuild on retry because an interrupted concurrent build can leave an invalid index.
DROP INDEX CONCURRENTLY IF EXISTS scfd.ix_work_item_open;
CREATE INDEX CONCURRENTLY ix_work_item_open ON scfd.work_item (priority DESC, due_at, id)
    WHERE state IN ('queued', 'running');
