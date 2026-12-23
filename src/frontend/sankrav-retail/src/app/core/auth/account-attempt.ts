import { idbTransaction, openIndexedDb, withIndexedDb } from '../storage/indexeddb.util';

const TAB = 'retail.account.attempt';
const STORE = 'keys';
const LIFETIME_MS = 5 * 60 * 1000;
const utf8 = new TextEncoder();

export interface JoinedShop {
  userId: string;
  shopId: string;
}

export interface AccountAttempt {
  joined?: JoinedShop;
  tabSecret: string;
  mode: 'web' | 'join' | 'app';
  ownerKey?: string;
  firstShopUserId?: string;
  requireMfa?: boolean;
  owner?: { userId: string; sessionId: string | null };
}

interface Envelope {
  handle: string;
  iv: string;
  ciphertext: string;
}

interface AttemptKey {
  key: CryptoKey;
  expires: number;
}

function openKeys(): Promise<IDBDatabase> {
  return openIndexedDb({
    name: 'retail-account-attempts',
    version: 1,
    blockedMessage: 'Account storage unavailable',
    onUpgrade: (db) => db.createObjectStore(STORE).createIndex('expires', 'expires'),
  });
}

async function saveKey(handle: string, entry: AttemptKey): Promise<void> {
  await withIndexedDb(openKeys, async (db) => {
    const tx = db.transaction(STORE, 'readwrite');
    const keys = tx.objectStore(STORE);
    keys.add(entry, handle);
    // Tabs closed before returning cannot remove their keys. Sweep those on the next start.
    const expired = keys.index('expires').openCursor(IDBKeyRange.upperBound(Date.now()));
    expired.onsuccess = () => {
      const cursor = expired.result;
      if (!cursor) return;
      cursor.delete();
      cursor.continue();
    };
    await idbTransaction(tx);
  });
}

// Reading and deleting share a transaction so a copied envelope cannot redeem the same key twice.
function spendKey(handle: string): Promise<AttemptKey | undefined> {
  return withIndexedDb(openKeys, async (db) => {
    const tx = db.transaction(STORE, 'readwrite');
    const keys = tx.objectStore(STORE);
    const entry = keys.get(handle);
    keys.delete(handle);
    await idbTransaction(tx);
    return entry.result as AttemptKey | undefined;
  });
}

function bytes(base64: string): Uint8Array<ArrayBuffer> {
  return Uint8Array.from(atob(base64), (char) => char.charCodeAt(0));
}

function readAndRemove(): Envelope | null {
  const raw = sessionStorage.getItem(TAB);
  sessionStorage.removeItem(TAB);
  if (!raw || raw.length > 4096) return null;
  const envelope = JSON.parse(raw) as Envelope;
  return typeof envelope?.handle === 'string' ? envelope : null;
}

export async function discardAttempt(): Promise<void> {
  try {
    const entry = readAndRemove();
    if (entry) await spendKey(entry.handle);
  } catch {
    // Nothing may be reused. Leftover keys expire and are swept by the next successful start.
  }
}

export async function protectAttempt(attempt: AccountAttempt): Promise<void> {
  // Only the tab has the envelope. IndexedDB keeps the per-attempt, non-exportable CryptoKey.
  const handle = crypto.randomUUID();
  const iv = crypto.getRandomValues(new Uint8Array(12));
  const expires = Date.now() + LIFETIME_MS;
  const key = await crypto.subtle.generateKey({ name: 'AES-GCM', length: 256 }, false, ['encrypt', 'decrypt']);
  const algorithm = { name: 'AES-GCM', iv, additionalData: utf8.encode(handle + ':' + expires) };
  const sealed = await crypto.subtle.encrypt(algorithm, key, utf8.encode(JSON.stringify(attempt)));
  const envelope: Envelope = {
    handle,
    iv: btoa(String.fromCharCode(...iv)),
    ciphertext: btoa(String.fromCharCode(...new Uint8Array(sealed))),
  };
  await saveKey(handle, { key, expires });
  try {
    sessionStorage.setItem(TAB, JSON.stringify(envelope));
  } catch {
    await spendKey(handle);
    throw new Error('Account storage unavailable');
  }
}

export async function takeAttempt(): Promise<AccountAttempt | null> {
  try {
    const envelope = readAndRemove();
    if (!envelope) return null;
    const { handle, iv, ciphertext } = envelope;
    const entry = await spendKey(handle);
    if (!entry || entry.expires <= Date.now() || entry.key.extractable) return null;
    const algorithm = { name: 'AES-GCM', iv: bytes(iv), additionalData: utf8.encode(handle + ':' + entry.expires) };
    const plaintext = await crypto.subtle.decrypt(algorithm, entry.key, bytes(ciphertext));
    return JSON.parse(new TextDecoder().decode(plaintext)) as AccountAttempt;
  } catch {
    // Missing browser storage, a legacy envelope or a failed authentication tag requires a fresh start.
    return null;
  }
}
