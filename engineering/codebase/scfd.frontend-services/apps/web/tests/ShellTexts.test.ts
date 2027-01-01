import { describe, expect, it } from 'vitest';
import { brokenTexts, textsOf } from '../../../packages/fe-scfd/tests/TextRules';
import { ShellTexts } from '../src/application/texts/ShellTexts';

describe('the shell texts', () => {
  it('hold no empty text and render every value', () => {
    expect(brokenTexts(textsOf(ShellTexts))).toEqual([]);
  });
});
