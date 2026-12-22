import { HttpClient, HttpErrorResponse, HttpHeaders, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { catchError, finalize, map, of, takeUntil, tap, timeout, type Observable } from 'rxjs';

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

const CACHE_KEY_PREFIX = 'sankrav-retail.invoiceFormat.v1';
const POST_CREATE_WARNING_PREFIX = 'sankrav-retail.invoiceFormat.postCreateWarning.v1';
export const SHOP_LOGO_FETCH_TIMEOUT_MS = 3_000;

interface CachedLogoEntry {
  readonly version: string | null;
  readonly etag: string | null;
  readonly blob: Blob;
}

export interface FetchShopLogoOptions {
  readonly cacheVersion?: string | null;
  readonly timeoutMs?: number;
}

@Injectable({ providedIn: 'root' })
export class ShopInvoiceFormatService {
  private readonly http = inject(HttpClient);
  private readonly context = inject(ShopContextService);
  private readonly logoMemoryCache = new Map<string, CachedLogoEntry>();

  constructor() {
    if (typeof this.context.onDetach === 'function') {
      this.context.onDetach(() => {
        this.logoMemoryCache.clear();
      });
    }
  }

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
        tap((settings) => {
          this.evictCachedLogo(scope.userId, shopId);
          this.cacheFormat(scope.userId, shopId, settings);
        }),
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
        tap((settings) => {
          this.evictCachedLogo(scope.userId, shopId);
          this.cacheFormat(scope.userId, shopId, settings);
        }),
        finalize(() => pending.release()),
      );
  }

  fetchLogoObjectUrl(
    shopId: string,
    scope?: ShopScope,
    fetchOptions?: FetchShopLogoOptions,
  ): Observable<string | null> {
    if (scope) {
      assertCurrentScope(this.context, scope, scope);
    }

    const cacheKey = this.resolveLogoCacheKey(shopId, scope);
    const cached = cacheKey ? this.logoMemoryCache.get(cacheKey) : undefined;
    const requestedVersion = fetchOptions?.cacheVersion ?? null;
    if (cached && requestedVersion !== null && cached.version === requestedVersion) {
      return of(this.toObjectUrl(cached.blob));
    }

    const stream = this.withOptionalTimeout(
      this.requestLogoBlob(shopId, scope, cached?.etag ?? null),
      fetchOptions?.timeoutMs,
    ).pipe(
      map((response) => this.storeLogoResponse(cacheKey, requestedVersion, response.body, response.headers.get('ETag'))),
      catchError((error: unknown) => of(this.recoverNotModifiedLogo(error, cacheKey, requestedVersion, cached))),
    );

    return scope ? stream.pipe(takeUntil(this.context.changes$)) : stream;
  }

  private resolveLogoCacheKey(shopId: string, scope: ShopScope | undefined): string | null {
    const userId = scope ? scope.userId : (this.context.scope()?.userId ?? null);
    return this.logoCacheKey(userId, shopId);
  }

  private withOptionalTimeout<T>(source: Observable<T>, timeoutMs: number | undefined): Observable<T> {
    return timeoutMs && timeoutMs > 0 ? source.pipe(timeout(timeoutMs)) : source;
  }

  private requestLogoBlob(shopId: string, scope: ShopScope | undefined, etag: string | null) {
    const headers = etag ? new HttpHeaders({ 'If-None-Match': etag }) : undefined;
    const options = scope
      ? { observe: 'response' as const, responseType: 'blob' as const, headers, context: scopedRequestContext(scope) }
      : { observe: 'response' as const, responseType: 'blob' as const, headers };
    return this.http.get(SHOP_ENDPOINTS.invoiceFormatLogo(shopId), options);
  }

  private storeLogoResponse(
    cacheKey: string | null,
    version: string | null,
    blob: Blob | null,
    etag: string | null,
  ): string | null {
    if (!blob || blob.size === 0) {
      return null;
    }
    if (cacheKey) {
      this.logoMemoryCache.set(cacheKey, { version, etag, blob });
    }
    return this.toObjectUrl(blob);
  }

  private recoverNotModifiedLogo(
    error: unknown,
    cacheKey: string | null,
    version: string | null,
    cached: CachedLogoEntry | undefined,
  ): string | null {
    if (!(error instanceof HttpErrorResponse) || error.status !== 304 || !cached) {
      return null;
    }
    if (cacheKey) {
      this.logoMemoryCache.set(cacheKey, {
        ...cached,
        version,
        etag: error.headers.get('ETag') ?? cached.etag,
      });
    }
    return this.toObjectUrl(cached.blob);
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

  recordPostCreateWarning(
    userId: string | null | undefined,
    shopId: string,
    messageKey: string,
  ): void {
    const key = this.postCreateWarningKey(userId, shopId);
    if (!key) {
      return;
    }

    try {
      sessionStorage.setItem(key, messageKey);
    } catch {
      // Ignore restricted sessionStorage environments.
    }
  }

  clearPostCreateWarning(
    userId: string | null | undefined,
    shopId: string,
  ): void {
    const key = this.postCreateWarningKey(userId, shopId);
    if (!key) {
      return;
    }

    try {
      sessionStorage.removeItem(key);
    } catch {
      // Ignore restricted sessionStorage environments.
    }
  }

  consumePostCreateWarning(
    userId: string | null | undefined,
    shopId: string,
  ): string | null {
    const key = this.postCreateWarningKey(userId, shopId);
    if (!key) {
      return null;
    }

    try {
      const value = sessionStorage.getItem(key);
      if (value) {
        sessionStorage.removeItem(key);
      }
      return value;
    } catch {
      return null;
    }
  }

  private evictCachedLogo(userId: string | null | undefined, shopId: string): void {
    const key = this.logoCacheKey(userId, shopId);
    if (key) {
      this.logoMemoryCache.delete(key);
    }
  }

  private toObjectUrl(blob: Blob): string | null {
    return blob.size > 0 && typeof URL.createObjectURL === 'function' ? URL.createObjectURL(blob) : null;
  }

  private logoCacheKey(userId: string | null | undefined, shopId: string): string | null {
    if (!userId || !shopId) {
      return null;
    }
    return `${userId}::${shopId}`;
  }

  private cacheKey(userId: string | null | undefined, shopId: string): string | null {
    if (!userId || !shopId) {
      return null;
    }
    return `${CACHE_KEY_PREFIX}::${userId}::${shopId}`;
  }

  private postCreateWarningKey(userId: string | null | undefined, shopId: string): string | null {
    if (!userId || !shopId) {
      return null;
    }
    return `${POST_CREATE_WARNING_PREFIX}::${userId}::${shopId}`;
  }
}
