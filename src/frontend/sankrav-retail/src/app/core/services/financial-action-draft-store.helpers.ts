import type { ScopeOwner } from '../context/shop-scope';
import { isScopeChangeError } from '../context/scoped-request';
import { openIndexedDb } from '../storage/indexeddb.util';
import { classifyFinancialOperationFailure } from './financial-operation-intent.service';

export interface FinancialDraftRecord<D, P> {
  schemaVersion: 1;
  userId: string;
  shopId: string;
  targetId: string;
  revision: number;
  draft: D;
  pending: { operationKey: string; payload: P; status: 'sending' | 'unknown' } | null;
  confirmedOperationKey: string | null;
  updatedAt: string;
}

export type DraftUpdate<D, P> = (
  current: FinancialDraftRecord<D, P> | null,
  proofs: IDBObjectStore,
) => FinancialDraftRecord<D, P> | null;

export interface DraftStoreOptions<D, P> {
  namespace: string;
  diagnosticName: string;
  conflict: () => Error;
  payload: (draft: D, operationKey: string) => P;
  externalKey?: (draft: D) => string | undefined;
  pendingPrefix?: (targetId: string) => string | undefined;
  notify?: boolean;
  preventCompletedTarget?: boolean;
  classifyFailure?: (error: unknown, wasUnknown: boolean) => 'unknown' | 'rejected';
  resolveAlias?: {
    readonly canonicalTarget: (targetId: string) => string;
    readonly selectDraft: (
      records: FinancialDraftRecord<D, P>[],
      targetId: string,
    ) => FinancialDraftRecord<D, P> | null;
  };
}

export interface TransactOptions {
  readonly preventCompletedTarget?: boolean;
  readonly pendingPrefix?: string;
  readonly includeAliases?: boolean;
}

export function classifyDraftFailure(error: unknown, wasUnknown: boolean): 'unknown' | 'rejected' {
  const code = (error as { error?: { code?: string; title?: string } })?.error;
  return wasUnknown ||
    isScopeChangeError(error) ||
    code?.code === 'Operation.PayloadMismatch' ||
    code?.title === 'Operation.PayloadMismatch' ||
    classifyFinancialOperationFailure(error) !== 'rejected'
    ? 'unknown'
    : 'rejected';
}

export function openDraftDatabase(
  namespace: string,
  diagnosticName: string,
  storeName: string,
  confirmationsName: string,
): Promise<IDBDatabase> {
  return openIndexedDb({
    name: namespace,
    version: 3,
    blockedMessage: `${diagnosticName} storage is blocked.`,
    onUpgrade: (database, transaction) => {
      const proofs = database.objectStoreNames.contains(confirmationsName)
        // IndexedDB supplies the version-change transaction during upgrade.
        // eslint-disable-next-line @typescript-eslint/no-non-null-assertion
        ? transaction!.objectStore(confirmationsName)
        : database.createObjectStore(confirmationsName, {
            keyPath: ['userId', 'shopId', 'targetId', 'operationKey'],
          });
      if (!proofs.indexNames.contains('target')) {
        proofs.createIndex('target', ['userId', 'shopId', 'targetId']);
      }
      if (!database.objectStoreNames.contains(storeName)) {
        database.createObjectStore(storeName, {
          keyPath: ['userId', 'shopId', 'targetId'],
        });
      }
    },
  });
}

export function findPendingPeer<D, P>(
  records: FinancialDraftRecord<D, P>[],
  scope: ScopeOwner,
  pendingPrefix: string,
) {
  type Draft = FinancialDraftRecord<D, P>;
  return records.find(
    (x): x is Draft & { pending: NonNullable<Draft['pending']> } =>
      x.userId === scope.userId &&
      x.shopId === scope.shopId &&
      x.targetId.startsWith(pendingPrefix) &&
      !!x.pending,
  );
}
