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

function positiveUnits(quantity: number | null): quantity is number {
  return quantity !== null && Number.isSafeInteger(quantity) && quantity > 0;
}

function validCost(cost: number | null): cost is number {
  return typeof cost === 'number' && Number.isFinite(cost) && cost >= 0;
}

export function canSplitLot(quantity: number | null, cost: number | null): boolean {
  return positiveUnits(quantity) && quantity >= 2 && validCost(cost);
}

function lotErrors(lot: GridLot, grouped: number, remaining: number, batchCount: number) {
  const skipped = lot.quantity === 0;
  const invalidQuantity = !skipped && !positiveUnits(lot.quantity);
  const over = !skipped && !invalidQuantity && grouped > remaining;
  const duplicate = !skipped && batchCount > 1;
  const blocked = !skipped && (lot.invalid || invalidQuantity || !validCost(lot.totalPurchaseCost) || over || duplicate);
  return { skipped, invalidQuantity, over, duplicate, blocked };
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
    if (!positiveUnits(lot.quantity)) continue;
    const id = lot.purchaseOrderLineId;
    const quantity = lot.quantity;
    quantities.set(id, (quantities.get(id) ?? 0) + quantity);
    batches.set(identity(lot), (batches.get(identity(lot)) ?? 0) + 1);
    if (validCost(lot.totalPurchaseCost)) total += toScaled(lot.totalPurchaseCost, 2);
    units += quantity;
  }
  const rows = lots.map((lot, index) => {
    const line = byId.get(lot.purchaseOrderLineId);
    const remaining = line?.remainingQuantity ?? line?.expectedQuantity ?? 0;
    const grouped = quantities.get(lot.purchaseOrderLineId) ?? 0;
    const errors = lotErrors(lot, grouped, remaining, batches.get(identity(lot)) ?? 0);
    const splittable = !!line && canSplitLot(lot.quantity, lot.totalPurchaseCost);
    const partial = grouped < remaining;
    const status = lotStatus(lot, errors.blocked, partial);
    const search = [line?.description, lot.barcode, lot.batchNumber].join(' ').toLocaleLowerCase();
    return {
      id: lot.clientLineId, index, line, remaining, status, search, splittable,
      ...errors,
      exception: errors.skipped || errors.blocked || partial,
    };
  });
  return {
    rows,
    units,
    cost: fromScaled(total, 2),
    items: quantities.size,
    invalidQuantity: rows.some(row => row.invalidQuantity),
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
