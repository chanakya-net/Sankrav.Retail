import { Injectable, Injector, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import type { CreateShopRequest } from '../../features/shops/services/shop.service';
import type { UpdateShopInvoiceFormatRequest } from '../../features/shops/services/shop-invoice-format.models';
import { AccountNavigation } from './account-navigation';
import { AuthService } from './auth.service';

const STORAGE = 'retail.account.owner';
export type OwnerAction =
  | { kind: 'switch'; shopId: string }
  | { kind: 'create'; payload: CreateShopRequest; invoiceFormat?: UpdateShopInvoiceFormatRequest; logoFile?: File | null };
interface Intent {
  expires: number;
  userId: string;
  sourceShopId?: string | null;
  key: string;
  action: OwnerAction;
  logo?: { name: string; type: string; content: string };
}

async function readLogo(file: File) {
  const bytes = new Uint8Array(await file.arrayBuffer());
  let content = '';
  for (const byte of bytes) content += String.fromCharCode(byte);
  return { name: file.name, type: file.type, content: btoa(content) };
}

@Injectable({ providedIn: 'root' })
export class OwnerIntent {
  readonly prompt = signal<OwnerAction | null>(null);
  readonly busy = signal(false);
  readonly failed = signal(false);
  private readonly auth = inject(AuthService);
  private readonly injector = inject(Injector);
  private resume?: Intent;
  private sessionId?: string | null;

  offer(action: Extract<OwnerAction, { kind: 'switch' }>): void {
    this.failed.set(false);
    this.sessionId = this.auth.session()?.sessionId;
    this.prompt.set(action);
  }

  pendingKey(): string | undefined {
    try {
      const intent = JSON.parse(sessionStorage.getItem(STORAGE) ?? 'null') as Intent | null;
      if (intent && intent.expires > Date.now()) return intent.key;
      sessionStorage.removeItem(STORAGE);
    } catch {
      // No resumable intent when storage is unavailable.
    }
    return undefined;
  }

  async proceed(create?: Extract<OwnerAction, { kind: 'create' }>): Promise<boolean> {
    if (this.busy()) return false;
    this.busy.set(true);
    this.failed.set(false);
    try {
      const current = this.auth.session();
      const action = create ?? this.prompt();
      if (create && !current) return false;
      if (current && (!action || (!create && this.sessionId !== current.sessionId))) return false;
      const key = current && action ? await this.saveAndSignOut(action) : this.pendingKey();
      if (!key || this.auth.session()) return false;
      const url = await this.injector.get(AccountNavigation).start('web', null, true, key);
      if (this.auth.session()) return false;
      location.assign(url);
      return true;
    } catch {
      this.failed.set(true);
      return false;
    } finally {
      this.busy.set(false);
    }
  }

  private async saveAndSignOut(action: OwnerAction): Promise<string | undefined> {
    const session = this.auth.session();
    if (!session) return;
    const key = crypto.randomUUID();
    const logo = action.kind === 'create' && action.logoFile ? await readLogo(action.logoFile) : undefined;
    const intent: Intent = {
      key, userId: session.user.id, sourceShopId: session.activeShopId, expires: Date.now() + 300_000, logo,
      action: action.kind === 'switch' ? action : { ...action, logoFile: null },
    };
    const active = this.auth.session();
    if (!active || active.sessionId !== session.sessionId || active.user.id !== session.user.id ||
        active.activeShopId !== session.activeShopId) return;
    sessionStorage.setItem(STORAGE, JSON.stringify(intent));
    // End the old central session before requesting guided enrolment.
    await firstValueFrom(this.auth.signOut());
    this.prompt.set(null);
    return key;
  }

  authorize(key: string | undefined, userId: string): void {
    this.resume = undefined;
    const raw = sessionStorage.getItem(STORAGE);
    sessionStorage.removeItem(STORAGE);
    if (!raw || !key) return;
    const intent = JSON.parse(raw) as Intent;
    if (intent.key === key && intent.userId === userId && intent.expires > Date.now()) {
      this.resume = intent;
    }
  }

  private currentIntent(userId: string | undefined): Intent | undefined {
    const intent = this.resume;
    if (!intent) return undefined;
    const active = this.auth.session();
    if (!userId || intent.userId !== userId || intent.expires <= Date.now() ||
        (intent.action.kind === 'create' && (active?.user.id !== userId || intent.sourceShopId !== active.activeShopId))) {
      this.resume = undefined;
      return undefined;
    }
    return intent;
  }

  hasShopDraft(userId: string | undefined): boolean {
    return this.currentIntent(userId)?.action.kind === 'create';
  }

  take(userId?: string): OwnerAction | null {
    const intent = this.currentIntent(userId);
    this.resume = undefined;
    if (!intent) return null;
    const { action, logo } = intent;
    if (action.kind === 'switch' || !logo) return action;
    const bytes = Uint8Array.from(atob(logo.content), (byte) => byte.charCodeAt(0));
    return { ...action, logoFile: new File([bytes], logo.name, { type: logo.type }) };
  }
}
