import { fromScaled, roundDiv, toScaled } from '../../../shared/utils/scaled-decimal';
import type { PurchaseOrderLine } from '../services/purchase-order.service';

export type ReceiptFilter = 'all' | 'exceptions' | 'blocked';

interface GridLot {
  readonly clientLineId: string;
  readonly purchaseOrderLineId: string;
  readonly barcode: string;
  readonly batchNumber: string;
  readonly quantity: number | null;
  readonly totalPurchaseCost: number | null;
  readonly invalid: boolean;
}

export function lineCost(unitCost: number, quantity: number): number {
  return fromScaled(roundDiv(toScaled(unitCost, 6) * BigInt(quantity), 10000n), 2);
}

export function splitCost(cost: number, quantity: number, split: number): [number, number] {
  const total = toScaled(cost, 2);
  const part = roundDiv(total * BigInt(split), BigInt(quantity));
  return [fromScaled(total - part, 2), fromScaled(part, 2)];
}

function quantityError(quantity: number | null, grouped: number, remaining: number): boolean {
  return quantity === null || !Number.isSafeInteger(quantity) || quantity < 0 || grouped > remaining;
}

export function receivingGrid(lines: readonly PurchaseOrderLine[], lots: readonly GridLot[]) {
  const byId = new Map(lines.map(line => [line.lineId, line]));
  const quantities = new Map<string, number>();
  const batches = new Map<string, number>();
  const identity = (lot: GridLot) =>
    JSON.stringify([byId.get(lot.purchaseOrderLineId)?.itemId, lot.batchNumber.trim()]);
  let total = 0n;
  let units = 0;
  for (const lot of lots) {
    if (lot.quantity === 0) continue;
    const id = lot.purchaseOrderLineId;
    const quantity = lot.quantity ?? 0;
    quantities.set(id, (quantities.get(id) ?? 0) + quantity);
    batches.set(identity(lot), (batches.get(identity(lot)) ?? 0) + 1);
    total += toScaled(lot.totalPurchaseCost ?? 0, 2);
    units += quantity;
  }
  const rows = lots.map((lot, index) => {
    const line = byId.get(lot.purchaseOrderLineId);
    const remaining = line?.remainingQuantity ?? line?.expectedQuantity ?? 0;
    const grouped = quantities.get(lot.purchaseOrderLineId) ?? 0;
    const skipped = lot.quantity === 0;
    const over = !skipped && quantityError(lot.quantity, grouped, remaining);
    const duplicate = !skipped && (batches.get(identity(lot)) ?? 0) > 1;
    const blocked = !skipped && (lot.invalid || over || duplicate);
    const partial = grouped < remaining;
    const status = lotStatus(lot, blocked, partial);
    const search = [line?.description, lot.barcode, lot.batchNumber].join(' ').toLocaleLowerCase();
    return {
      id: lot.clientLineId, index, line, remaining, skipped, over, duplicate, blocked, status, search,
      exception: skipped || blocked || partial,
    };
  });
  return {
    rows,
    units,
    cost: fromScaled(total, 2),
    items: quantities.size,
    exceptions: rows.filter(row => row.exception).length,
    blocked: rows.filter(row => row.blocked).length,
  };
}

function lotStatus(lot: GridLot, blocked: boolean, partial: boolean): string {
  if (lot.quantity === 0) return 'skipped';
  if (!lot.barcode.trim()) return 'missingBarcode';
  if (!lot.batchNumber.trim()) return 'missingBatch';
  if (blocked) return 'invalid';
  return partial ? 'partial' : 'ready';
}
