/** Micro-dollars in one dollar. @internal */
const MicroUsdPerUsd = 1_000_000;

/** A sum below this is shown with four decimals (dollars). @internal */
const TinyUsd = 0.01;

/** A cost counted in micro-dollars, as short as its size allows: `$0.0003`, `$0.012`, `$1.25`. */
export function formatMicroUsd(microUsd: number) {
  const dollars = microUsd / MicroUsdPerUsd;
  if (dollars === 0) return '$0';
  if (dollars < TinyUsd) return `$${dollars.toFixed(4)}`;
  if (dollars < 1) return `$${dollars.toFixed(3)}`;
  return `$${dollars.toFixed(2)}`;
}
