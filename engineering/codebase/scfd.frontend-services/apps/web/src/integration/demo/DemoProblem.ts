import type { DemoParams, DemoSay, DemoTextKey } from './DemoTexts';

/** The refusals the demo answers with: each status with the service's title and code for it. @internal */
const Refusals = {
  400: { title: 'Bad Request', code: 'Validation' },
  404: { title: 'Not Found', code: 'NotFound' },
  409: { title: 'Conflict', code: 'Conflict' },
  503: { title: 'Service Unavailable', code: 'ExternalUnavailable' },
} as const;

/** @internal */
const ProblemHeaders = { 'Content-Type': 'application/problem+json' };

/** One refused field: its path in the request's body, and why. */
export interface DemoFieldError {
  readonly property: string;
  readonly key: DemoTextKey;
  readonly params?: DemoParams;
}

/** Answers a refusal as the service does: its sentence, with the message key and the values a host words it from. */
export function demoProblem(
  say: DemoSay,
  status: keyof typeof Refusals,
  key: DemoTextKey,
  params: DemoParams = {},
): Response {
  return Response.json(
    { ...Refusals[status], status, detail: say(key, params), messageKey: key, params },
    { status, headers: ProblemHeaders },
  );
}

/** Answers a refused body as the service does: each field with its path, its rule's key and its sentence. */
export function demoFieldProblem(say: DemoSay, fields: readonly DemoFieldError[]): Response {
  const errors = fields.map(({ property, key, params = {} }) => ({
    property,
    code: key,
    message: say(key, params),
    params,
  }));
  const detail = [...new Set(errors.map((error) => error.message))].join(' ');
  return Response.json({ ...Refusals[400], status: 400, detail, errors }, { status: 400, headers: ProblemHeaders });
}
