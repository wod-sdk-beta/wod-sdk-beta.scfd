// @vitest-environment node
import { ESLint } from 'eslint';
import { describe, expect, it } from 'vitest';

const eslint = new ESLint();
// Load the parser/plugins before timing assertions about the layer rules themselves.
await eslint.calculateConfigForFile('src/application/system/Invalid.ts');

describe('application boundaries', () => {
  it('rejects a presentation import from application orchestration', async () => {
    const [result] = await eslint.lintText(
      "import Page from '../../presentation/console/pages/HomePage.vue'; void Page;",
      { filePath: 'src/application/system/Invalid.ts' },
    );
    expect(result?.messages.some((message) => message.ruleId === 'no-restricted-imports')).toBe(true);
  });

  it('allows the system integration seam', async () => {
    const [result] = await eslint.lintText("import { systemApi } from '../../integration/system'; void systemApi;", {
      filePath: 'src/application/system/Valid.ts',
    });
    expect(result?.messages).toEqual([]);
  });
});

/** Lints a page holding one import and returns what the boundary rule said about it. */
async function lintPage(statement: string) {
  const [result] = await eslint.lintText(`<script setup lang="ts">\n${statement}\n</script>\n`, {
    filePath: 'src/presentation/console/pages/ProbePage.vue',
  });
  return result!.messages.filter((message) => message.ruleId === 'no-restricted-imports');
}

describe('page boundaries', () => {
  it.each([
    "import { systemApi } from '../../../integration/system'; void systemApi;",
    "import { ThemeStorageKey } from '../../../bootstrap/theme'; void ThemeStorageKey;",
    "import { createScfdClient } from '@wod-sdk-beta/fe-scfd/kit'; void createScfdClient;",
  ])('rejects a page reaching past its layer: %s', async (statement) => {
    expect(await lintPage(statement)).toHaveLength(1);
  });

  it('allows the panels, the contracts and the application hooks', async () => {
    const statement = [
      "import { HomePanel } from '@wod-sdk-beta/fe-scfd/admin';",
      "import { PipelineStageKind } from '@wod-sdk-beta/fe-scfd/contracts';",
      "import { useGalleryView } from '../../../application/preferences/UseGalleryView';",
      'void [HomePanel, PipelineStageKind, useGalleryView];',
    ].join('\n');
    expect(await lintPage(statement)).toEqual([]);
  });
});
