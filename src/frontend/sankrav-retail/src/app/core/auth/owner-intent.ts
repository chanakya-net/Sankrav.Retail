import { Injectable, Injector, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import type { CreateShopRequest } from '../../features/shops/services/shop.service';
import type { UpdateShopInvoiceFormatRequest } from '../../features/shops/services/shop-invoice-format.models';
import { AccountNavigation } from './account-navigation';
import { AuthService } from './auth.service';

const STORAGE = 'retail.account.owner';
type Action =
  | { kind: 'switch'; shopId: string }
  | { kind: 'create'; payload: CreateShopRequest; invoiceFormat?: UpdateShopInvoiceFormatRequest; logoFile?: File | null };
interface Intent {
  expires: number;
  userId: string;
  key: string;
  action: Action;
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
  readonly prompt = signal<Action | null>(null);
  readonly busy = signal(false);
  readonly failed = signal(false);
  private readonly auth = inject(AuthService);
  private readonly injector = inject(Injector);
  private resume?: Intent;
  private sessionId?: string | null;

  offer(action: Action): void {
    this.failed.set(false);
    this.sessionId = this.auth.session()?.sessionId;
    this.prompt.set(action);
  }

  async proceed(): Promise<void> {
    const action = this.prompt();
    const session = this.auth.session();
    if (!session || !action || this.busy() || this.sessionId !== session.sessionId) return;
    this.busy.set(true);
    try {
      const key = crypto.randomUUID();
      const logo = action.kind === 'create' && action.logoFile ? await readLogo(action.logoFile) : undefined;
      const intent: Intent = {
        key, userId: session.user.id, expires: Date.now() + 300_000, logo,
        action: action.kind === 'switch' ? action : { ...action, logoFile: null },
      };
      if (this.auth.session()?.sessionId !== this.sessionId) return;
      sessionStorage.setItem(STORAGE, JSON.stringify(intent));
      // End the old central session before requesting guided enrolment.
      await firstValueFrom(this.auth.signOut());
      location.assign(await this.injector.get(AccountNavigation).start('web', null, true, key));
    } catch {
      this.failed.set(true);
    } finally {
      this.busy.set(false);
    }
  }

  authorize(key: string | undefined, userId: string): void {
    const raw = sessionStorage.getItem(STORAGE);
    sessionStorage.removeItem(STORAGE);
    if (!raw || !key) return;
    const intent = JSON.parse(raw) as Intent;
    if (intent.key === key && intent.userId === userId && intent.expires > Date.now()) {
      this.resume = intent;
    }
  }

  take(userId?: string): Action | null {
    const intent = this.resume;
    this.resume = undefined;
    if (!intent || intent.userId !== userId || intent.expires <= Date.now()) return null;
    const { action, logo } = intent;
    if (action.kind === 'switch' || !logo) return action;
    const bytes = Uint8Array.from(atob(logo.content), (byte) => byte.charCodeAt(0));
    return { ...action, logoFile: new File([bytes], logo.name, { type: logo.type }) };
  }
}
