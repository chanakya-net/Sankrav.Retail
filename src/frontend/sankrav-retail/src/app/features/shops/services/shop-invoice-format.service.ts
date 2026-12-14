import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { catchError, finalize, map, of, takeUntil, tap, type Observable } from 'rxjs';

import { SHOP_ENDPOINTS } from '../../../core/auth/auth.constants';
import { ShopContextService } from '../../../core/context/shop-context.service';
import { assertCurrentScope, scopedRequestContext } from '../../../core/context/scoped-request';
import type { ShopScope } from '../../../core/context/shop-scope';
import {
  ALLOWED_SHOP_LOGO_MIME_TYPES,
  MAX_SHOP_LOGO_BYTES,
  type ShopInvoiceFormatSettingsDto,
  type UpdateShopInvoiceFormatRequest,
} from './shop-invoice-format.models';

const CACHE_KEY_PREFIX = 'intelibill.invoiceFormat.v1';

@Injectable({ providedIn: 'root' })
export class ShopInvoiceFormatService {
  private readonly http = inject(HttpClient);
  private readonly context = inject(ShopContextService);

  get(scope: ShopScope, shopId = scope.shopId): Observable<ShopInvoiceFormatSettingsDto> {
    assertCurrentScope(this.context, scope, scope);
    return this.http
      .get<ShopInvoiceFormatSettingsDto>(SHOP_ENDPOINTS.invoiceFormat(shopId), {
        context: scopedRequestContext(scope),
      })
      .pipe(
        tap((settings) => this.cacheFormat(scope.userId, shopId, settings)),
        takeUntil(this.context.changes$),
      );
  }

  update(
    scope: ShopScope,
    shopId: string,
    payload: UpdateShopInvoiceFormatRequest,
  ): Observable<ShopInvoiceFormatSettingsDto> {
    assertCurrentScope(this.context, scope, scope);
    const pending = this.context.beginMutation();
    return this.http
      .put<ShopInvoiceFormatSettingsDto>(SHOP_ENDPOINTS.invoiceFormat(shopId), payload, {
        context: scopedRequestContext(scope),
      })
      .pipe(
        tap((settings) => this.cacheFormat(scope.userId, shopId, settings)),
        finalize(() => pending.release()),
      );
  }

  uploadLogo(
    scope: ShopScope,
    shopId: string,
    file: File,
    expectedVersion?: number,
  ): Observable<ShopInvoiceFormatSettingsDto> {
    assertCurrentScope(this.context, scope, scope);
    const formData = new FormData();
    formData.append('file', file, file.name);
    if (expectedVersion !== undefined) {
      formData.append('expectedVersion', String(expectedVersion));
    }

    const pending = this.context.beginMutation();
    return this.http
      .post<ShopInvoiceFormatSettingsDto>(SHOP_ENDPOINTS.invoiceFormatLogo(shopId), formData, {
        context: scopedRequestContext(scope),
      })
      .pipe(
        tap((settings) => this.cacheFormat(scope.userId, shopId, settings)),
        finalize(() => pending.release()),
      );
  }

  removeLogo(
    scope: ShopScope,
    shopId: string,
    expectedVersion?: number,
  ): Observable<ShopInvoiceFormatSettingsDto> {
    assertCurrentScope(this.context, scope, scope);
    let params = new HttpParams();
    if (expectedVersion !== undefined) {
      params = params.set('expectedVersion', String(expectedVersion));
    }

    const pending = this.context.beginMutation();
    return this.http
      .delete<ShopInvoiceFormatSettingsDto>(SHOP_ENDPOINTS.invoiceFormatLogo(shopId), {
        params,
        context: scopedRequestContext(scope),
      })
      .pipe(
        tap((settings) => this.cacheFormat(scope.userId, shopId, settings)),
        finalize(() => pending.release()),
      );
  }

  fetchLogoObjectUrl(shopId: string, scope?: ShopScope): Observable<string | null> {
    if (scope) {
      assertCurrentScope(this.context, scope, scope);
    }

    const options = scope
      ? { responseType: 'blob' as const, context: scopedRequestContext(scope) }
      : { responseType: 'blob' as const };

    const stream = this.http.get(SHOP_ENDPOINTS.invoiceFormatLogo(shopId), options).pipe(
      map((blob) => (blob.size > 0 && typeof URL.createObjectURL === 'function' ? URL.createObjectURL(blob) : null)),
      catchError(() => of(null)),
    );

    return scope ? stream.pipe(takeUntil(this.context.changes$)) : stream;
  }

  validateLogoFile(file: File): string | null {
    if (file.size <= 0) {
      return 'shops.invoiceFormat.errors.logoRequired';
    }
    if (file.size > MAX_SHOP_LOGO_BYTES) {
      return 'shops.invoiceFormat.errors.logoTooLarge';
    }
    if (!ALLOWED_SHOP_LOGO_MIME_TYPES.includes(file.type.toLowerCase())) {
      return 'shops.invoiceFormat.errors.logoUnsupported';
    }
    return null;
  }

  readCachedFormat(userId: string | null | undefined, shopId: string): ShopInvoiceFormatSettingsDto | null {
    const key = this.cacheKey(userId, shopId);
    if (!key) {
      return null;
    }

    try {
      const raw = localStorage.getItem(key);
      if (!raw) {
        return null;
      }
      const parsed = JSON.parse(raw) as ShopInvoiceFormatSettingsDto;
      return parsed && parsed.shopId === shopId ? parsed : null;
    } catch {
      return null;
    }
  }

  cacheFormat(
    userId: string | null | undefined,
    shopId: string,
    settings: ShopInvoiceFormatSettingsDto | null | undefined,
  ): void {
    const key = this.cacheKey(userId, shopId);
    if (!key || !settings) {
      return;
    }

    try {
      localStorage.setItem(key, JSON.stringify(settings));
    } catch {
      // Ignore browser storage quota restrictions.
    }
  }

  private cacheKey(userId: string | null | undefined, shopId: string): string | null {
    if (!userId || !shopId) {
      return null;
    }
    return `${CACHE_KEY_PREFIX}::${userId}::${shopId}`;
  }
}
