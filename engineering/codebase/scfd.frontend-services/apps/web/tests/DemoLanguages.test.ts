import { describe, expect, it } from 'vitest';
import { EnglishDemo } from '../src/application/language/texts/EnglishDemo';
import { RussianDemo } from '../src/application/language/texts/RussianDemo';
import { UzbekDemo } from '../src/application/language/texts/UzbekDemo';
import { createDemoScfdClient } from '../src/integration/demo/CreateDemoScfdClient';
import type { DemoTexts } from '../src/integration/demo/DemoTexts';

/** A demo whose reader switches the language on the way, as the shell's account menu does. */
function demoOf(first: DemoTexts) {
  let texts = first;
  return { api: createDemoScfdClient(() => texts), read: (next: DemoTexts) => (texts = next) };
}

type Answer<Value> = { readonly ok: true; readonly value: Value } | { readonly ok: false };
const valueOf = <Value>(answer: Answer<Value>) => {
  if (!answer.ok) throw new Error('The demo refused a read');
  return answer.value;
};

describe('the demo server in the language of its reader', () => {
  it('serves its labels in it, and in the next one after a switch', async () => {
    const { api, read } = demoOf(RussianDemo);
    const source = valueOf(await api.listContentSourceOverview()).find((row) => row.name === 'Afisha.uz')!;
    const labels = async () => {
      const page = valueOf(await api.queryContentSourcePosts(source.contentSourceId, {}));
      const capabilities = valueOf(await api.getContentSourceCapabilities(source.contentSourceId));
      const pipeline = valueOf(await api.listPipelines()).find(
        (row) => row.contentSourceId === source.contentSourceId,
      )!;
      const process = valueOf(await api.pipelineStages!.list(pipeline.id)).at(-1)!;
      const overview = valueOf(await api.listContentSourceOverview());
      const processed = valueOf(await api.queryContentSourceProcessed!(source.contentSourceId, {})).items;
      const [subject] = valueOf(await api.subjects!.search({})).data;
      return {
        facets: page.facets.map((facet) => facet.label),
        section: page.facets[1]!.options[0]!.label,
        capabilities: (capabilities.configuration!.scopeSchema as { sections: { label: string }[] }).sections[0]!.label,
        overview: overview.find((row) => row.contentSourceId === source.contentSourceId)!.sections[0]!.label,
        processors: Object.values(process.processorLabels!),
        topics: [...new Set(processed.flatMap((post) => post.tags.domains.map((domain) => domain.label)))],
        subject: subject!.primaryDomainLabel,
      };
    };
    expect(await labels()).toEqual({
      facets: ['Тип', 'Раздел', 'Язык', 'Доступность'],
      section: 'Мода',
      capabilities: 'Мода',
      overview: 'Мода',
      processors: ['Сохранённые данные', 'Условия аренды'],
      topics: expect.arrayContaining(['Стиль и мода', 'Фотография']) as string[],
      subject: 'Женская мода',
    });
    read(UzbekDemo);
    expect(await labels()).toMatchObject({
      facets: ['Turi', "Bo'lim", 'Til', 'Mavjudligi'],
      section: 'Moda',
      overview: 'Moda',
    });
  });

  it('says why a stored run failed in it, though the run ended before the switch', async () => {
    const { api, read } = demoOf(EnglishDemo);
    const sentences = async () =>
      new Set(valueOf(await api.listRuns([])).flatMap((run) => (run.message ? [run.message] : [])));
    expect(await sentences()).toContain('Direct fetch deadline expired.');
    read(RussianDemo);
    const russian = [...(await sentences())];
    expect(russian).toContain('Время прямого запроса истекло.');
    expect(russian.filter((sentence) => !/[а-яё]/i.test(sentence))).toEqual([]);
  });

  it('refuses in it, with the key and the values a host words the refusal from', async () => {
    const { api } = demoOf(RussianDemo);
    const unknown = '00000000-0000-4000-8000-999999999999';
    const missing = await api.pipelineStages!.list(unknown);
    expect(!missing.ok && missing.failure.problem).toMatchObject({
      status: 404,
      detail: `Конвейер с идентификатором ${unknown} не найден.`,
      messageKey: 'pipelines.not_found',
      params: { pipelineId: unknown },
    });
  });

  it('refuses each field in it, by its path, with the counted form the number takes', async () => {
    const { api } = demoOf(RussianDemo);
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
          message: 'Интервал должен быть не меньше 5 минут.',
          params: { MinMinutes: 5 },
        },
        { property: 'schedules[1].every', message: 'Интервал сбора подробностей должен быть не меньше 15 секунд.' },
        { property: 'schedules[1].stage.batchSize', params: { From: 1, To: 500 } },
      ],
    });
  });

  it('names a pipeline declared without a name by its section, in the default language', async () => {
    const { api } = demoOf(RussianDemo);
    const pipelines = valueOf(await api.listPipelines());
    const { contentSourceId } = pipelines.find((row) => row.name === 'Afisha · Fashion')!;
    const url = 'https://www.afisha.uz/ru/theatre';
    const declared = valueOf(
      await api.declarePipeline({ contentSourceId, scope: { url, isRestrictedToPath: true, parameters: {} } }),
    );
    expect(declared.name).toBe('Afisha.uz · Theatre');
  });
});
