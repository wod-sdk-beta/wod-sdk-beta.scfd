-- Older code reads the same results without the index; the results stay, only the index goes. A rollback runs in one
-- transaction, which DROP INDEX CONCURRENTLY refuses, so it drops the index plainly as 031's rollback does.
DROP INDEX IF EXISTS scfd.ix_processing_results_link;
