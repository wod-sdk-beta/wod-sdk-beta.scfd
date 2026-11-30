-- Gives the AI module's records back the harvest:post: subjects and the harvest:current-answer label 034 replaced.

DO $$
BEGIN
    IF to_regclass('ai.ai_inferences') IS NOT NULL THEN
        UPDATE ai.ai_inferences SET subject = 'harvest:post:' || substr(subject, 11) WHERE subject LIKE 'scfd:post:%';
    END IF;
    IF to_regclass('ai.ai_eval_items') IS NOT NULL THEN
        UPDATE ai.ai_eval_items SET subject = 'harvest:post:' || substr(subject, 11) WHERE subject LIKE 'scfd:post:%';
        UPDATE ai.ai_eval_items SET labelled_by = 'harvest:current-answer' WHERE labelled_by = 'scfd:current-answer';
    END IF;
END
$$;
