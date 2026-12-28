/** The step a count is abbreviated by. @internal */
const Thousand = 1000;

/** Below this many thousands a count keeps one decimal. @internal */
const RoundedThousandsLimit = 10;

/** A decimal part that is only zero. @internal */
const TrailingZeroDecimal = /\.0$/;

/** A count as short as its size allows, `186`, `1.4k`, `12k`; `thousands` writes the abbreviated unit. */
export function formatShortCount(count: number, thousands: (value: string) => string) {
  if (count < Thousand) return String(count);
  const value = count / Thousand;
  return thousands(
    value < RoundedThousandsLimit ? value.toFixed(1).replace(TrailingZeroDecimal, '') : String(Math.round(value)),
  );
}
