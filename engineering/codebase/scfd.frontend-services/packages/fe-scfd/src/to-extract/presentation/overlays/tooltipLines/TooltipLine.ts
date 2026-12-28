/** Defines the tone of a tooltip line; a line without one takes the tooltip's own text colour. */
export const TooltipLineTone = {
  /** Refers to the quiet text of a hint. */
  Muted: 'muted',
  /** Refers to the caution text. */
  Warning: 'warning',
  /** Refers to the error text. */
  Danger: 'danger',
} as const;

export type TooltipLineTone = (typeof TooltipLineTone)[keyof typeof TooltipLineTone];

/** Represents one fact of a stacked tooltip, drawn on its own line. */
export interface TooltipLine {
  /** The line's words. */
  readonly text: string;
  /** The text colour. */
  readonly tone?: TooltipLineTone;
}

/** Contains each tone's text colour. */
export const TooltipLineToneClass: Readonly<Record<TooltipLineTone, string>> = {
  [TooltipLineTone.Muted]: 'text-muted-foreground',
  [TooltipLineTone.Warning]: 'text-warning',
  [TooltipLineTone.Danger]: 'text-destructive',
};

/** Joins the lines into plain text, one per row, for a tooltip's `content`. */
export function tooltipLinesText(lines: readonly TooltipLine[]): string {
  return lines.map(({ text }) => text).join('\n');
}
