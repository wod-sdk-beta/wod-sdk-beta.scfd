/** The texts of an orientation gate. */
export interface OrientationGateLabels {
  /** What to do, in a few words. */
  readonly title: string;
  /** Why, in one sentence. */
  readonly description: string;
  /** The button that turns the screen where the browser can. */
  readonly turn: string;
  /** What to do when the browser refused to turn it. */
  readonly refused: string;
}

/** The labels a caller leaves out, for a gate that asks for the wide side. */
export const DefaultOrientationGateLabels: OrientationGateLabels = {
  title: 'Turn your phone',
  description: 'This view needs a wide screen.',
  turn: 'Turn the screen for me',
  refused: 'The browser did not turn the screen. Switch the rotation lock off and turn the phone.',
};
