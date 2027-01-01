import { describe, expect, it } from 'vitest';
import { demoClient } from './DemoClient';

type Answer<Value> = { readonly ok: true; readonly value: Value } | { readonly ok: false };
const valueOf = <Value>(answer: Answer<Value>) => {
  if (!answer.ok) throw new Error('The demo refused a read');
  return answer.value;
};

describe('the demo server', () => {
  it('serves its labels', async () => {
    const api = demoClient();
    const source = valueOf(await api.listContentSourceOverview()).find((row) => row.name === 'Afisha.uz')!;
    const page = valueOf(await api.queryContentSourcePosts(source.contentSourceId, {}));
    const capabilities = valueOf(await api.getContentSourceCapabilities(source.contentSourceId));
    const pipeline = valueOf(await api.listPipelines()).find((row) => row.contentSourceId === source.contentSourceId)!;
    const process = valueOf(await api.pipelineStages!.list(pipeline.id)).at(-1)!;
    const processed = valueOf(await api.queryContentSourceProcessed!(source.contentSourceId, {})).items;
    const [subject] = valueOf(await api.subjects!.search({})).data;

    expect({
      facets: page.facets.map((facet) => facet.label),
      section: page.facets[1]!.options[0]!.label,
      capabilities: (capabilities.configuration!.scopeSchema as { sections: { label: string }[] }).sections[0]!.label,
      overview: source.sections[0]!.label,
      processors: Object.values(process.processorLabels!),
      topics: [...new Set(processed.flatMap((post) => post.tags.domains.map((domain) => domain.label)))],
      subject: subject!.primaryDomainLabel,
    }).toEqual({
      facets: ['Type', 'Section', 'Language', 'Availability'],
      section: 'Fashion',
      capabilities: 'Fashion',
      overview: 'Fashion',
      processors: ['Saved reading', 'Rental terms'],
      topics: expect.arrayContaining(['Style & Fashion', 'Photography']) as string[],
      subject: "Women's Fashion",
    });
  });

  it('says why a stored run failed', async () => {
    const api = demoClient();
    const sentences = valueOf(await api.listRuns([])).flatMap((run) => (run.message ? [run.message] : []));

    expect(sentences).toContain('Direct fetch deadline expired.');
  });

  it('refuses with the key and the values a host can word the refusal from', async () => {
    const api = demoClient();
    const unknown = '00000000-0000-4000-8000-999999999999';
    const missing = await api.pipelineStages!.list(unknown);

    expect(!missing.ok && missing.failure.problem).toMatchObject({
      status: 404,
      detail: `No pipeline has the id ${unknown}.`,
      messageKey: 'pipelines.not_found',
      params: { pipelineId: unknown },
    });
  });

  it('refuses each field by its path, with the values its message names', async () => {
    const api = demoClient();
    const pipeline = valueOf(await api.listPipelines())[0]!;
    const row = { isEnabled: true, timeZone: 'Asia/Tashkent', modeType: 'interval' } as const;
    const refused = await api.updatePipeline(pipeline.id, {
      scope: pipeline.scope,
      schedules: [
        { ...row, type: 'capture', every: 'PT1M' },
        { ...row, type: 'postFollowUpCapture', every: 'PT5S', stage: { batchSize: 501 }, isEnabled: false },
      ],
    });

    expect(!refused.ok && refused.failure.problem).toMatchObject({
      status: 400,
      code: 'Validation',
      errors: [
        {
          property: 'schedules[0].every',
          code: 'schedules.interval_too_short',
          message: 'An interval schedule runs every 5 minutes or more.',
          params: { MinMinutes: 5 },
        },
        {
          property: 'schedules[1].every',
          message: 'A Post FollowUp Capture interval schedule runs every 15 seconds or more.',
        },
        { property: 'schedules[1].stage.batchSize', params: { From: 1, To: 500 } },
      ],
    });
  });

  it('names a pipeline declared without a name by its section', async () => {
    const api = demoClient();
    const pipelines = valueOf(await api.listPipelines());
    const { contentSourceId } = pipelines.find((row) => row.name === 'Afisha · Fashion')!;
    const url = 'https://www.afisha.uz/ru/theatre';
    const declared = valueOf(
      await api.declarePipeline({ contentSourceId, scope: { url, isRestrictedToPath: true, parameters: {} } }),
    );

    expect(declared.name).toBe('Afisha.uz · Theatre');
  });
});
