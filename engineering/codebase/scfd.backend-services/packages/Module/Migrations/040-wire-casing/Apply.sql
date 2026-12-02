-- lint-allow: expand-only a value move: the stored host pause reasons and AI failure reasons change their casing, and old code reads none of the new ones
-- 040-wire-casing: each wire vocabulary reaches the API in one casing (v0.3 iteration 2). The store keeps snake_case text and
-- the wire writes camelCase from the typed enum; the AI failure reasons are camelCase text on both.
--
--   - host_state.pause_reason held the FetchOutcome member name (RateLimited); it holds the snake_case text (rate_limited)
--     the pipeline and run columns already use
--   - the error of a post-tags or an extraction answer, and the last_error of a queued pass, held a kebab-case reason
--     (schema-invalid, rate-limited); they hold the camelCase reason (schemaInvalid, rateLimited)
--   - only old values change, so a rerun finds nothing left to do

UPDATE scfd.host_state
SET pause_reason = lower(regexp_replace(pause_reason, '([a-z0-9])([A-Z])', '\1_\2', 'g'))
WHERE pause_reason ~ '^[A-Z][A-Za-z0-9]*$';

UPDATE scfd.post_tags SET error = CASE error
    WHEN 'schema-invalid' THEN 'schemaInvalid' WHEN 'not-configured' THEN 'notConfigured' WHEN 'rate-limited' THEN 'rateLimited'
    WHEN 'provider-unavailable' THEN 'providerUnavailable' WHEN 'bad-request' THEN 'badRequest' WHEN 'provider-failed' THEN 'providerFailed'
    WHEN 'ai-unavailable' THEN 'aiUnavailable' WHEN 'no-model' THEN 'noModel' WHEN 'budget-exhausted' THEN 'budgetExhausted'
    WHEN 'use-case-missing' THEN 'useCaseMissing' WHEN 'use-case-incompatible' THEN 'useCaseIncompatible'
    WHEN 'prompt-unavailable' THEN 'promptUnavailable' WHEN 'answer-invalid' THEN 'answerInvalid' ELSE error END
WHERE error IN ('schema-invalid', 'not-configured', 'rate-limited', 'provider-unavailable', 'bad-request', 'provider-failed', 'ai-unavailable',
    'no-model', 'budget-exhausted', 'use-case-missing', 'use-case-incompatible', 'prompt-unavailable', 'answer-invalid');

UPDATE scfd.post_extractions SET error = CASE error
    WHEN 'schema-invalid' THEN 'schemaInvalid' WHEN 'not-configured' THEN 'notConfigured' WHEN 'rate-limited' THEN 'rateLimited'
    WHEN 'provider-unavailable' THEN 'providerUnavailable' WHEN 'bad-request' THEN 'badRequest' WHEN 'provider-failed' THEN 'providerFailed'
    WHEN 'ai-unavailable' THEN 'aiUnavailable' WHEN 'no-model' THEN 'noModel' WHEN 'budget-exhausted' THEN 'budgetExhausted'
    WHEN 'use-case-missing' THEN 'useCaseMissing' WHEN 'use-case-incompatible' THEN 'useCaseIncompatible'
    WHEN 'prompt-unavailable' THEN 'promptUnavailable' WHEN 'answer-invalid' THEN 'answerInvalid' ELSE error END
WHERE error IN ('schema-invalid', 'not-configured', 'rate-limited', 'provider-unavailable', 'bad-request', 'provider-failed', 'ai-unavailable',
    'no-model', 'budget-exhausted', 'use-case-missing', 'use-case-incompatible', 'prompt-unavailable', 'answer-invalid');

UPDATE scfd.post_work SET last_error = CASE last_error
    WHEN 'schema-invalid' THEN 'schemaInvalid' WHEN 'not-configured' THEN 'notConfigured' WHEN 'rate-limited' THEN 'rateLimited'
    WHEN 'provider-unavailable' THEN 'providerUnavailable' WHEN 'bad-request' THEN 'badRequest' WHEN 'provider-failed' THEN 'providerFailed'
    WHEN 'ai-unavailable' THEN 'aiUnavailable' WHEN 'no-model' THEN 'noModel' WHEN 'budget-exhausted' THEN 'budgetExhausted'
    WHEN 'use-case-missing' THEN 'useCaseMissing' WHEN 'use-case-incompatible' THEN 'useCaseIncompatible'
    WHEN 'prompt-unavailable' THEN 'promptUnavailable' WHEN 'answer-invalid' THEN 'answerInvalid' ELSE last_error END
WHERE last_error IN ('schema-invalid', 'not-configured', 'rate-limited', 'provider-unavailable', 'bad-request', 'provider-failed', 'ai-unavailable',
    'no-model', 'budget-exhausted', 'use-case-missing', 'use-case-incompatible', 'prompt-unavailable', 'answer-invalid');
