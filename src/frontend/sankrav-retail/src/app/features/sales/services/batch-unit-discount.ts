import { MONEY_SCALE, PERCENT_SCALE, percentOf, roundDiv, toScaled } from './offline-money.math';
import type { SellableGoodsDto } from './sale.models';

/** Quote one unit using the same extraction and discount rounding as the sale preview. */
export function batchUnitDiscount(
  row: Pick<SellableGoodsDto, 'salesPrice' | 'taxIncluded' | 'taxRatePercent'>,
  percent: number,
  noGst: boolean,
) {
  const price = toScaled(row.salesPrice, MONEY_SCALE);
  const tax = row.taxIncluded && !noGst ? toScaled(row.taxRatePercent, PERCENT_SCALE) : 0n;
  const base = roundDiv(price * 10_000n, 10_000n + tax);
  const discount = percentOf(base, toScaled(percent, PERCENT_SCALE));
  return { price, tax, base, discount };
}
