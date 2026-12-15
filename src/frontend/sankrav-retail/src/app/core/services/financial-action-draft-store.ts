import { Observable, Subject } from 'rxjs';
import type { ScopeOwner } from '../context/shop-scope';
import {
  type DraftStoreOptions,
  type DraftUpdate,
  type FinancialDraftRecord,
  type TransactOptions,
  classifyDraftFailure,
  findPendingPeer,
  openDraftDatabase,
} from './financial-action-draft-store.helpers';

export type { FinancialDraftRecord };
/** Shared version-3 storage engine. Namespaces and wire payload adapters preserve existing records. */
export class FinancialActionDraftStore<D, P extends { operationKey: string }> {
  constructor(private readonly options: DraftStoreOptions<D, P>) {}
  private readonly changed = new Subject<void>();
  watch(): Observable<void> {
    return new Observable((subscriber) => {
      const subscription = this.changed.subscribe(() => subscriber.next());
      const channel =
        typeof BroadcastChannel === 'undefined'
          ? null
          : new BroadcastChannel(this.options.namespace);
      if (channel) channel.onmessage = () => subscriber.next();
      return () => {
        subscription.unsubscribe();
        channel?.close();
      };
    });
  }
  private notify() {
    if (!this.options.notify) return;
    this.changed.next();
    if (typeof BroadcastChannel !== 'undefined') {
      const channel = new BroadcastChannel(this.options.namespace);
      channel.postMessage('changed');
      channel.close();
    }
  }
  private readonly store = 'drafts';
  private readonly confirmations = 'confirmations';
  async list(scope: ScopeOwner): Promise<FinancialDraftRecord<D, P>[]> {
    const db = await this.open();
    try {
      return await new Promise((resolve, reject) => {
        const tx = db.transaction(this.store, 'readonly');
        const request = tx.objectStore(this.store).getAll();
        request.onsuccess = () =>
          resolve(
            (request.result as FinancialDraftRecord<D, P>[]).filter(
              (x) => x.userId === scope.userId && x.shopId === scope.shopId,
            ),
          );
        request.onerror = () => reject(request.error);
      });
    } finally {
      db.close();
    }
  }
  async load(scope: ScopeOwner, targetId: string): Promise<FinancialDraftRecord<D, P> | null> {
    const resolvedTarget = this.options.resolveAlias?.canonicalTarget(targetId) ?? targetId;
    return this.transact(scope, resolvedTarget, 'readonly', (current) => current, {
      includeAliases: !!this.options.resolveAlias,
    });
  }
  save(
    scope: ScopeOwner,
    targetId: string,
    draft: D,
    expectedRevision: number,
  ): Promise<FinancialDraftRecord<D, P>> {
    return this.edit(scope, targetId, draft, expectedRevision, false);
  }
  prepare(
    scope: ScopeOwner,
    targetId: string,
    draft: D,
    expectedRevision: number,
  ): Promise<FinancialDraftRecord<D, P>> {
    return this.edit(scope, targetId, draft, expectedRevision, true);
  }
  private async edit(
    scope: ScopeOwner,
    targetId: string,
    draft: D,
    revision: number,
    prepare: boolean,
  ): Promise<FinancialDraftRecord<D, P>> {
    const snapshot = structuredClone(draft);
    const resolvedTarget = this.options.resolveAlias?.canonicalTarget(targetId) ?? targetId;
    const record = await this.transact(
      scope,
      resolvedTarget,
      'readwrite',
      (current) => {
        if (prepare && current?.pending)
          return {
            ...current,
            revision: current.revision + 1,
            pending: { ...current.pending, status: 'unknown' },
            updatedAt: new Date().toISOString(),
          };
        if (
          current?.pending ||
          current?.confirmedOperationKey ||
          (current?.revision ?? 0) !== revision
        )
          throw this.options.conflict();
        const operationKey = prepare
          ? (this.options.externalKey?.(snapshot) ?? crypto.randomUUID())
          : null;
        return {
          schemaVersion: 1,
          userId: scope.userId,
          shopId: scope.shopId,
          targetId: resolvedTarget,
          revision: revision + 1,
          draft: snapshot,
          pending: operationKey
            ? {
                operationKey,
                status: 'sending',
                payload: this.payload(snapshot, operationKey),
              }
            : null,
          confirmedOperationKey: null,
          updatedAt: new Date().toISOString(),
        };
      },
      {
        preventCompletedTarget: this.options.preventCompletedTarget ?? true,
        pendingPrefix: prepare ? this.options.pendingPrefix?.(resolvedTarget) : undefined,
        includeAliases: !!this.options.resolveAlias,
      },
    );
    return record;
  }
  /** A reopened retry must establish its uncertainty durably before it may send. The identity
   * and frozen content are checked inside the same claim transaction, so a disappeared or
   * replaced operation cannot be sent from an earlier in-memory snapshot. */
  async claimRecovery(
    scope: ScopeOwner,
    targetId: string,
    operationKey: string,
    payload: P,
  ): Promise<FinancialDraftRecord<D, P>> {
    const expectedPayload = JSON.stringify(payload);
    const claimed = await this.transact(scope, targetId, 'readwrite', (current) => {
      if (
        !current?.pending ||
        current.pending.operationKey !== operationKey ||
        JSON.stringify(current.pending.payload) !== expectedPayload
      )
        throw this.options.conflict();
      return {
        ...current,
        revision: current.revision + 1,
        pending: { ...current.pending, status: 'unknown' },
        updatedAt: new Date().toISOString(),
      };
    });
    return claimed;
  }

  async markUnknown(scope: ScopeOwner, targetId: string, operationKey: string): Promise<void> {
    await this.transact(scope, targetId, 'readwrite', (current) =>
      current?.pending?.operationKey === operationKey
        ? {
            ...current,
            revision: current.revision + 1,
            pending: { ...current.pending, status: 'unknown' },
            updatedAt: new Date().toISOString(),
          }
        : current,
    );
  }
  async settle(
    scope: ScopeOwner,
    targetId: string,
    operationKey: string,
    outcome: 'confirmed' | 'rejected',
    confirmation?: { response: unknown },
  ): Promise<FinancialDraftRecord<D, P> | null> {
    return this.transact(scope, targetId, 'readwrite', (current, proofs) => {
      if (
        current?.pending?.operationKey === operationKey &&
        outcome === 'confirmed' &&
        confirmation
      )
        proofs.put({
          userId: scope.userId,
          shopId: scope.shopId,
          targetId,
          operationKey,
          ...structuredClone(confirmation),
        });
      return current?.pending?.operationKey === operationKey
        ? {
            ...current,
            revision: current.revision + 1,
            pending: null,
            confirmedOperationKey: outcome === 'confirmed' ? operationKey : null,
            updatedAt: new Date().toISOString(),
          }
        : current;
    });
  }
  /** The current durable status, rather than a pre-HTTP snapshot, owns failure settlement. */
  async settleFailure(
    scope: ScopeOwner,
    targetId: string,
    operationKey: string,
    error: unknown,
    recovery: boolean,
  ): Promise<{
    record: FinancialDraftRecord<D, P> | null;
    outcome: 'unknown' | 'rejected';
    matched: boolean;
  }> {
    let outcome: 'unknown' | 'rejected' = 'unknown';
    let matched = false;
    const record = await this.transact(scope, targetId, 'readwrite', (current) => {
      if (current?.pending?.operationKey !== operationKey) return current;
      matched = true;
      const classifier = this.options.classifyFailure ?? classifyDraftFailure;
      outcome = classifier(error, recovery || current.pending.status === 'unknown');
      return {
        ...current,
        revision: current.revision + 1,
        pending: outcome === 'unknown' ? { ...current.pending, status: 'unknown' } : null,
        updatedAt: new Date().toISOString(),
      };
    });
    return { record, outcome, matched };
  }

  /** Immutable, operation-specific evidence survives another tab cleaning the draft tombstone. */
  async isConfirmed(scope: ScopeOwner, targetId: string, operationKey: string): Promise<boolean> {
    let confirmed = false;
    await this.transact(scope, targetId, 'readonly', (current, proofs) => {
      confirmed = current?.confirmedOperationKey === operationKey;
      const request = proofs.get([scope.userId, scope.shopId, targetId, operationKey]);
      request.onsuccess = () => {
        confirmed ||= !!request.result;
      };
      return current;
    });
    return confirmed;
  }

  async confirmation(
    scope: ScopeOwner,
    targetId: string,
    operationKey: string,
  ): Promise<{ response?: unknown } | null> {
    let result: { response?: unknown } | null = null;
    await this.transact(scope, targetId, 'readonly', (current, proofs) => {
      const request = proofs.get([scope.userId, scope.shopId, targetId, operationKey]);
      request.onsuccess = () => {
        result = request.result ?? null;
      };
      return current;
    });
    return result;
  }

  /** Only the exact confirmed operation may clean its draft; replacements are untouched. */
  async clearConfirmed(
    scope: ScopeOwner,
    targetId: string,
    operationKey: string,
  ): Promise<boolean> {
    let cleared = false;
    await this.transact(scope, targetId, 'readwrite', (current) => {
      if (current?.confirmedOperationKey !== operationKey) return current;
      cleared = true;
      return null;
    });
    return cleared;
  }

  /** A stale editor cannot discard another tab's pending work or a newer revision. */
  async discard(scope: ScopeOwner, targetId: string, expectedRevision: number): Promise<void> {
    await this.transact(scope, targetId, 'readwrite', (current) => {
      if (current && (current.pending || current.revision !== expectedRevision))
        throw this.options.conflict();
      return null;
    });
  }
  private payload(draft: D, operationKey: string): P {
    return this.options.payload(draft, operationKey);
  }

  private transact(
    scope: ScopeOwner,
    targetId: string,
    mode: IDBTransactionMode,
    update: (current: FinancialDraftRecord<D, P> | null, proofs: IDBObjectStore) => FinancialDraftRecord<D, P>,
    options?: TransactOptions,
  ): Promise<FinancialDraftRecord<D, P>>;
  private transact(
    scope: ScopeOwner,
    targetId: string,
    mode: IDBTransactionMode,
    update: DraftUpdate<D, P>,
    options?: TransactOptions,
  ): Promise<FinancialDraftRecord<D, P> | null>;
  private async transact(
    scope: ScopeOwner,
    targetId: string,
    mode: IDBTransactionMode,
    update: DraftUpdate<D, P>,
    options: TransactOptions = {},
  ): Promise<FinancialDraftRecord<D, P> | null> {
    if (!scope.userId || !scope.shopId || !targetId) {
      throw new Error(`${this.options.diagnosticName} owner is incomplete.`);
    }
    const db = await this.open();
    try {
      return await new Promise((resolve, reject) => {
        const tx = db.transaction([this.store, this.confirmations], mode);
        const store = tx.objectStore(this.store);
        const key = [scope.userId, scope.shopId, targetId];
        let result: FinancialDraftRecord<D, P> | null = null;
        let failure: unknown;
        tx.oncomplete = () => {
          resolve(result);
          if (mode === 'readwrite') this.notify();
        };
        tx.onabort = tx.onerror = () =>
          reject(failure ?? tx.error ?? new Error(`${this.options.diagnosticName} storage transaction failed.`));
        const request = this.openRecordRequest(store, scope, key, !!options.includeAliases);
        request.onsuccess = () => {
          const applyUpdate = () => {
            try {
              const current = this.extractCurrent(request.result, targetId, !!options.includeAliases);
              result = update(current, tx.objectStore(this.confirmations));
              this.applyMutation({ tx, store, scope, targetId, key, mode }, current, result);
            } catch (error) {
              failure = error;
              tx.abort();
            }
          };
          const checkCompletion = () => {
            if (!options.preventCompletedTarget) {
              applyUpdate();
              return;
            }
            const proof = tx.objectStore(this.confirmations).index('target').get(key);
            proof.onsuccess = () => {
              if (proof.result) {
                failure = this.options.conflict();
                tx.abort();
              } else applyUpdate();
            };
          };
          if (!options.pendingPrefix) {
            checkCompletion();
            return;
          }
          const peers = store.getAll();
          peers.onsuccess = () => {
            const prior = findPendingPeer<D, P>(
              peers.result as FinancialDraftRecord<D, P>[],
              scope,
              options.pendingPrefix ?? '',
            );
            if (prior && prior.targetId !== targetId) {
              result = {
                ...prior,
                revision: prior.revision + 1,
                pending: { ...prior.pending, status: 'unknown' },
                updatedAt: new Date().toISOString(),
              };
              store.put(result);
            } else checkCompletion();
          };
        };
      });
    } finally {
      db.close();
    }
  }

  private openRecordRequest(
    store: IDBObjectStore,
    scope: ScopeOwner,
    key: IDBValidKey,
    includeAliases: boolean,
  ): IDBRequest {
    return includeAliases && this.options.resolveAlias
      ? store.getAll(IDBKeyRange.bound([scope.userId, scope.shopId], [scope.userId, scope.shopId, []]))
      : store.get(key);
  }

  private extractCurrent(
    raw: unknown,
    targetId: string,
    includeAliases: boolean,
  ): FinancialDraftRecord<D, P> | null {
    return includeAliases && this.options.resolveAlias
      ? this.options.resolveAlias.selectDraft(raw as FinancialDraftRecord<D, P>[], targetId)
      : ((raw as FinancialDraftRecord<D, P> | undefined) ?? null);
  }

  private applyMutation(
    ctx: {
      tx: IDBTransaction;
      store: IDBObjectStore;
      scope: ScopeOwner;
      targetId: string;
      key: IDBValidKey;
      mode: IDBTransactionMode;
    },
    current: FinancialDraftRecord<D, P> | null,
    result: FinancialDraftRecord<D, P> | null,
  ): void {
    if (ctx.mode !== 'readwrite') return;
    this.preserveConfirmation(ctx.tx, ctx.scope, ctx.targetId, result, current);
    if (result === current) return;
    if (result) ctx.store.put(result);
    if (current && result?.targetId !== current.targetId) {
      ctx.store.delete([ctx.scope.userId, ctx.scope.shopId, current.targetId]);
    } else if (!result) {
      ctx.store.delete(ctx.key);
    }
  }
  private preserveConfirmation(
    tx: IDBTransaction,
    scope: ScopeOwner,
    targetId: string,
    result: FinancialDraftRecord<D, P> | null,
    current: FinancialDraftRecord<D, P> | null,
  ): void {
    const operationKey =
      result?.confirmedOperationKey ??
      (result === null ? current?.confirmedOperationKey : null);
    if (operationKey) {
      const proofs = tx.objectStore(this.confirmations);
      const proof = proofs.get([scope.userId, scope.shopId, targetId, operationKey]);
      proof.onsuccess = () => {
        if (!proof.result)
          proofs.put({
            userId: scope.userId,
            shopId: scope.shopId,
            targetId,
            operationKey,
          });
      };
    }
  }

  private open(): Promise<IDBDatabase> {
    return openDraftDatabase(
      this.options.namespace,
      this.options.diagnosticName,
      this.store,
      this.confirmations,
    );
  }
}
