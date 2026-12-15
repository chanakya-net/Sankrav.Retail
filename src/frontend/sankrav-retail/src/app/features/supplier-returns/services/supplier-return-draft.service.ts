import { Injectable } from '@angular/core';
import { FinancialActionDraftStore } from '../../../core/services/financial-action-draft-store';
import { classifySupplierReturnFailure } from './supplier-return-errors';
import { guidIdentity } from './supplier-return-outcome';
import type {
  SupplierReturnDraftRecord,
  SupplierReturnEditableDraft,
  SupplierReturnMutationPayload,
} from './supplier-return.models';

function canonicalTarget(targetId: string): string {
  const separator = targetId.indexOf(':') + 1;
  return targetId.slice(0, separator) + guidIdentity(targetId.slice(separator));
}

function selectDraft(
  records: SupplierReturnDraftRecord[],
  targetId: string,
): SupplierReturnDraftRecord | null {
  const matches = records.filter((record) => canonicalTarget(record.targetId) === targetId);
  const canonical = matches.find((record) => record.targetId === targetId);
  // Older clients could leave a pending alias next to an editable canonical draft.
  return (
    (canonical?.pending ? canonical : matches.find((record) => record.pending)) ??
    (canonical?.confirmedOperationKey
      ? canonical
      : matches.find((record) => record.confirmedOperationKey)) ??
    canonical ??
    matches[0] ??
    null
  );
}

export class SupplierReturnDraftConflictError extends Error {
  constructor() {
    super('SupplierReturn draft changed in another tab or is frozen.');
  }
}

/** Typed adapter over the shared durable engine; existing namespace and legacy alias lookup are retained. */
@Injectable({ providedIn: 'root' })
export class SupplierReturnDraftService extends FinancialActionDraftStore<
  SupplierReturnEditableDraft,
  SupplierReturnMutationPayload
> {
  constructor() {
    super({
      diagnosticName: 'SupplierReturn',
      namespace: 'intelibill-supplier-returns',
      conflict: () => new SupplierReturnDraftConflictError(),
      payload: (draft, operationKey) => ({ ...draft.payload, operationKey }),
      preventCompletedTarget: false,
      classifyFailure: classifySupplierReturnFailure,
      resolveAlias: { canonicalTarget, selectDraft },
    });
  }
}
