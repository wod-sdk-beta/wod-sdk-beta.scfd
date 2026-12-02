-- Gives the stored host pause reasons their member names and the AI failure reasons their kebab-case form back, as 040 found them.

UPDATE scfd.host_state
SET pause_reason = replace(initcap(replace(pause_reason, '_', ' ')), ' ', '')
WHERE pause_reason ~ '^[a-z][a-z0-9]*(_[a-z0-9]+)*$';

UPDATE scfd.post_tags SET error = CASE error
    WHEN 'schemaInvalid' THEN 'schema-invalid'
    WHEN 'notConfigured' THEN 'not-configured'
    WHEN 'rateLimited' THEN 'rate-limited'
    WHEN 'providerUnavailable' THEN 'provider-unavailable'
    WHEN 'badRequest' THEN 'bad-request'
    WHEN 'providerFailed' THEN 'provider-failed'
    WHEN 'aiUnavailable' THEN 'ai-unavailable'
    WHEN 'noModel' THEN 'no-model'
    WHEN 'budgetExhausted' THEN 'budget-exhausted'
    WHEN 'useCaseMissing' THEN 'use-case-missing'
    WHEN 'useCaseIncompatible' THEN 'use-case-incompatible'
    WHEN 'promptUnavailable' THEN 'prompt-unavailable'
    WHEN 'answerInvalid' THEN 'answer-invalid' ELSE error END
WHERE error IN ('schemaInvalid', 'notConfigured', 'rateLimited', 'providerUnavailable', 'badRequest', 'providerFailed', 'aiUnavailable', 'noModel', 'budgetExhausted', 'useCaseMissing', 'useCaseIncompatible', 'promptUnavailable', 'answerInvalid');

UPDATE scfd.post_extractions SET error = CASE error
    WHEN 'schemaInvalid' THEN 'schema-invalid'
    WHEN 'notConfigured' THEN 'not-configured'
    WHEN 'rateLimited' THEN 'rate-limited'
    WHEN 'providerUnavailable' THEN 'provider-unavailable'
    WHEN 'badRequest' THEN 'bad-request'
    WHEN 'providerFailed' THEN 'provider-failed'
    WHEN 'aiUnavailable' THEN 'ai-unavailable'
    WHEN 'noModel' THEN 'no-model'
    WHEN 'budgetExhausted' THEN 'budget-exhausted'
    WHEN 'useCaseMissing' THEN 'use-case-missing'
    WHEN 'useCaseIncompatible' THEN 'use-case-incompatible'
    WHEN 'promptUnavailable' THEN 'prompt-unavailable'
    WHEN 'answerInvalid' THEN 'answer-invalid' ELSE error END
WHERE error IN ('schemaInvalid', 'notConfigured', 'rateLimited', 'providerUnavailable', 'badRequest', 'providerFailed', 'aiUnavailable', 'noModel', 'budgetExhausted', 'useCaseMissing', 'useCaseIncompatible', 'promptUnavailable', 'answerInvalid');

UPDATE scfd.post_work SET last_error = CASE last_error
    WHEN 'schemaInvalid' THEN 'schema-invalid'
    WHEN 'notConfigured' THEN 'not-configured'
    WHEN 'rateLimited' THEN 'rate-limited'
    WHEN 'providerUnavailable' THEN 'provider-unavailable'
    WHEN 'badRequest' THEN 'bad-request'
    WHEN 'providerFailed' THEN 'provider-failed'
    WHEN 'aiUnavailable' THEN 'ai-unavailable'
    WHEN 'noModel' THEN 'no-model'
    WHEN 'budgetExhausted' THEN 'budget-exhausted'
    WHEN 'useCaseMissing' THEN 'use-case-missing'
    WHEN 'useCaseIncompatible' THEN 'use-case-incompatible'
    WHEN 'promptUnavailable' THEN 'prompt-unavailable'
    WHEN 'answerInvalid' THEN 'answer-invalid' ELSE last_error END
WHERE last_error IN ('schemaInvalid', 'notConfigured', 'rateLimited', 'providerUnavailable', 'badRequest', 'providerFailed', 'aiUnavailable', 'noModel', 'budgetExhausted', 'useCaseMissing', 'useCaseIncompatible', 'promptUnavailable', 'answerInvalid');
