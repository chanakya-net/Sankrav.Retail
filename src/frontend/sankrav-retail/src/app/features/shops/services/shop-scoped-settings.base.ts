import { HttpClient } from '@angular/common/http';
import { inject } from '@angular/core';
import { type Observable, defer, finalize } from 'rxjs';

import { AuthService } from '../../../core/auth/auth.service';
import { ScopeMismatchError, scopedRequestContext } from '../../../core/context/scoped-request';
import { ShopContextService } from '../../../core/context/shop-context.service';

export abstract class ShopScopedSettingsBase {
  protected readonly http = inject(HttpClient);
  protected readonly auth = inject(AuthService);
  protected readonly context = inject(ShopContextService);

  activeShopId(): string | null {
    return this.auth.session()?.activeShopId ?? null;
  }

  role(): string {
    const session = this.auth.session();
    return session?.shops.find((s) => s.shopId === session.activeShopId)?.role.toLowerCase() ?? '';
  }

  scopeIdentity(): string {
    const scope = this.context.scope();
    return scope ? `${scope.userId}:${scope.shopId}:${scope.epoch}` : '';
  }

  protected owner(shopId: string): { userId: string; shopId: string } {
    const scope = this.context.scope();
    if (
      !scope ||
      scope.shopId !== shopId ||
      shopId !== this.activeShopId() ||
      scope.userId !== this.auth.session()?.user.id
    ) {
      throw new ScopeMismatchError();
    }
    return { userId: scope.userId, shopId };
  }

  protected scopedGet<T>(shopId: string, url: string): Observable<T> {
    return defer(() =>
      this.http.get<T>(url, { context: scopedRequestContext(this.owner(shopId)) }),
    );
  }

  protected ownerPut<T, B>(shopId: string, url: string, body: B): Observable<T> {
    return defer(() => {
      const owner = this.owner(shopId);
      if (this.role() !== 'owner') {
        throw new ScopeMismatchError();
      }
      const mutation = this.context.beginMutation();
      return this.http
        .put<T>(url, body, { context: scopedRequestContext(owner) })
        .pipe(finalize(() => mutation.release()));
    });
  }
}
