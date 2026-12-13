import { fromScaled, roundDiv, toScaled } from '../../../shared/utils/scaled-decimal';
import type { PurchaseOrderLine } from '../services/purchase-order.service';

export type ReceiptFilter = 'all' | 'exceptions' | 'blocked';

export const RECEIVING_BARCODE_MAX_LENGTH = 120;
export const RECEIVING_BATCH_MAX_LENGTH = 80;

export interface LotValidationError {
  readonly field: string;
  readonly messageKey: string;
}

export interface GridLot {
  readonly clientLineId: string;
  readonly purchaseOrderLineId: string;
  readonly barcode: string;
  readonly batchNumber: string;
  readonly quantity: number | null;
  readonly totalPurchaseCost: number | null;
  readonly mrp: number | null;
  readonly salesPrice: number | null;
  readonly taxRatePercent: number | null;
  readonly expiryDate: string | null;
  readonly manufacturingDate: string | null;
  readonly noGst: boolean;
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

function validPercentage(rate: number | null): rate is number {
  return typeof rate === 'number' && Number.isFinite(rate) && rate >= 0 && rate <= 100;
}

function positivePrice(price: number | null): price is number {
  return typeof price === 'number' && Number.isFinite(price) && price > 0;
}

export function canSplitLot(quantity: number | null, cost: number | null): boolean {
  return positiveUnits(quantity) && quantity >= 2 && validCost(cost);
}

function hasInvalidDateOrder(lot: GridLot): boolean {
  return Boolean(lot.expiryDate && lot.manufacturingDate && lot.manufacturingDate > lot.expiryDate);
}

function lotErrors(lot: GridLot, grouped: number, remaining: number, batchCount: number) {
  const skipped = lot.quantity === 0;
  const invalidQuantity = !skipped && !positiveUnits(lot.quantity);
  const over = !skipped && !invalidQuantity && grouped > remaining;
  const duplicate = !skipped && batchCount > 1;
  const invalidDateOrder = !skipped && hasInvalidDateOrder(lot);
  const blocked = !skipped && (
    lot.invalid ||
    invalidQuantity ||
    !validCost(lot.totalPurchaseCost) ||
    over ||
    duplicate ||
    invalidDateOrder
  );
  return { skipped, invalidQuantity, over, duplicate, invalidDateOrder, blocked };
}

function identityValidationErrors(
  lot: GridLot,
  errors: ReturnType<typeof lotErrors>,
): LotValidationError[] {
  const findings: LotValidationError[] = [];
  if (!lot.purchaseOrderLineId.trim()) {
    findings.push({ field: 'purchaseOrderLineId', messageKey: 'purchaseOrders.receiveDialog.validation.lineRequired' });
  }
  const barcode = lot.barcode.trim();
  if (!barcode) {
    findings.push({ field: 'barcode', messageKey: 'purchaseOrders.receiveDialog.validation.barcodeRequired' });
  } else if (barcode.length > RECEIVING_BARCODE_MAX_LENGTH) {
    findings.push({ field: 'barcode', messageKey: 'purchaseOrders.receiveDialog.validation.barcodeTooLong' });
  }
  const batch = lot.batchNumber.trim();
  if (!batch) {
    findings.push({ field: 'batchNumber', messageKey: 'purchaseOrders.receiveDialog.validation.batchRequired' });
  } else if (batch.length > RECEIVING_BATCH_MAX_LENGTH) {
    findings.push({ field: 'batchNumber', messageKey: 'purchaseOrders.receiveDialog.validation.batchTooLong' });
  }
  if (errors.invalidQuantity) {
    findings.push({ field: 'quantity', messageKey: 'purchaseOrders.receiving.invalidQuantity' });
  } else if (errors.over) {
    findings.push({ field: 'quantity', messageKey: 'purchaseOrders.receiveDialog.quantityOverRemaining' });
  }
  if (errors.duplicate) {
    findings.push({ field: 'batchNumber', messageKey: 'purchaseOrders.receiving.duplicateLot' });
  }
  return findings;
}

function pricingAndDateValidationErrors(
  lot: GridLot,
  errors: ReturnType<typeof lotErrors>,
): LotValidationError[] {
  const findings: LotValidationError[] = [];
  if (!validCost(lot.totalPurchaseCost)) {
    findings.push({ field: 'totalPurchaseCost', messageKey: 'purchaseOrders.receiveDialog.validation.totalCostInvalid' });
  }
  const mrpValid = validCost(lot.mrp);
  if (!mrpValid) {
    findings.push({ field: 'mrp', messageKey: 'purchaseOrders.receiveDialog.validation.mrpInvalid' });
  }
  const salesPriceValid = validCost(lot.salesPrice);
  if (!salesPriceValid) {
    findings.push({ field: 'salesPrice', messageKey: 'purchaseOrders.receiveDialog.validation.salesPriceInvalid' });
  } else if (mrpValid && lot.salesPrice > lot.mrp) {
    findings.push({ field: 'salesPrice', messageKey: 'purchaseOrders.receiveDialog.validation.salesPriceExceedsMrp' });
  }
  if (!lot.noGst && !validPercentage(lot.taxRatePercent)) {
    findings.push({ field: 'taxRatePercent', messageKey: 'purchaseOrders.receiveDialog.validation.taxRateInvalid' });
  }
  if (errors.invalidDateOrder) {
    findings.push({ field: 'expiryDate', messageKey: 'expiry.dateOrder' });
  }
  return findings;
}

function lotValidationErrors(
  lot: GridLot,
  errors: ReturnType<typeof lotErrors>,
): readonly LotValidationError[] {
  if (errors.skipped) return [];
  return [...identityValidationErrors(lot, errors), ...pricingAndDateValidationErrors(lot, errors)];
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
    const missingMrp = !errors.skipped && !positivePrice(lot.mrp);
    const missingSalesPrice = !errors.skipped && !positivePrice(lot.salesPrice);
    const missingPrice = missingMrp || missingSalesPrice;
    const validationErrors = lotValidationErrors(lot, errors);
    const search = [line?.description, lot.barcode, lot.batchNumber].join(' ').toLocaleLowerCase();
    return {
      id: lot.clientLineId, index, line, remaining, status, search, splittable,
      missingMrp, missingSalesPrice, missingPrice, validationErrors,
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
    missingPriceCount: rows.filter(row => row.missingPrice).length,
  };
}

function lotStatus(lot: GridLot, blocked: boolean, partial: boolean): string {
  if (lot.quantity === 0) return 'skipped';
  if (!lot.barcode.trim()) return 'missingBarcode';
  if (!lot.batchNumber.trim()) return 'missingBatch';
  if (blocked) return 'invalid';
  return partial ? 'partial' : 'ready';
}
