-- 034-scfd-ai-subjects: the AI module's records name an SCFD post by the eval subject scfd:post:{id}@{revision} and an
-- operator-free label by scfd:current-answer, no longer by the old code name harvest (docs: packages/Module/Tagging/tagging.md,
-- packages/Module/Reprocessing/reprocessing.md).
--
--   - the AI module sits beside SCFD in the schema ai only when the host turns it on; without its tables this file
--     changes nothing
--   - only rows still holding the old prefix change, so a rerun finds nothing left to do

DO $$
BEGIN
    IF to_regclass('ai.ai_inferences') IS NOT NULL THEN
        UPDATE ai.ai_inferences SET subject = 'scfd:post:' || substr(subject, 14) WHERE subject LIKE 'harvest:post:%';
    END IF;
    IF to_regclass('ai.ai_eval_items') IS NOT NULL THEN
        UPDATE ai.ai_eval_items SET subject = 'scfd:post:' || substr(subject, 14) WHERE subject LIKE 'harvest:post:%';
        UPDATE ai.ai_eval_items SET labelled_by = 'scfd:current-answer' WHERE labelled_by = 'harvest:current-answer';
    END IF;
END
$$;
