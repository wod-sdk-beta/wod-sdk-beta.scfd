import { mount } from '@vue/test-utils';
import { describe, expect, it } from 'vitest';
import {
  TooltipLines,
  tooltipLinesText,
  TooltipLineTone,
  type TooltipLine,
} from '../src/to-extract/presentation/overlays/tooltipLines';

const lines: readonly TooltipLine[] = [
  { text: 'Last read' },
  { text: 'The site refused it', tone: TooltipLineTone.Danger },
  { text: 'Press to try again', tone: TooltipLineTone.Muted },
];

describe('tooltip lines', () => {
  it('draws one fact per line, each with its own tone', () => {
    const drawn = mount(TooltipLines, { props: { lines } }).findAll('[data-tooltip-line]');
    expect(drawn.map((line) => [line.text(), line.attributes('data-tooltip-line')])).toEqual([
      ['Last read', ''],
      ['The site refused it', 'danger'],
      ['Press to try again', 'muted'],
    ]);
  });

  it('gives the same facts as plain text, one per row, and nothing for no line', () => {
    expect(tooltipLinesText(lines)).toBe('Last read\nThe site refused it\nPress to try again');
    expect(tooltipLinesText([])).toBe('');
  });
});
