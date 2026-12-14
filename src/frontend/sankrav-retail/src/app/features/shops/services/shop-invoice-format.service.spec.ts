import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

import { SHOP_ENDPOINTS } from '../../../core/auth/auth.constants';
import { ShopContextService } from '../../../core/context/shop-context.service';
import { MAX_SHOP_LOGO_BYTES, defaultShopInvoiceFormat } from './shop-invoice-format.models';
import { ShopInvoiceFormatService } from './shop-invoice-format.service';

function stubStorage(globalName: 'localStorage' | 'sessionStorage'): void {
  const store = new Map<string, string>();
  vi.stubGlobal(globalName, {
    getItem: (key: string) => store.get(key) ?? null,
    setItem: (key: string, value: string) => store.set(key, value),
    removeItem: (key: string) => store.delete(key),
    clear: () => store.clear(),
  });
}

function setup(): { service: ShopInvoiceFormatService; http: HttpTestingController; context: ShopContextService } {
  stubStorage('localStorage');
  stubStorage('sessionStorage');
  TestBed.configureTestingModule({
    providers: [provideHttpClient(), provideHttpClientTesting()],
  });
  return {
    service: TestBed.inject(ShopInvoiceFormatService),
    http: TestBed.inject(HttpTestingController),
    context: TestBed.inject(ShopContextService),
  };
}

describe('ShopInvoiceFormatService', () => {
  beforeEach(() => TestBed.resetTestingModule());
  afterEach(() => vi.unstubAllGlobals());

  it('validates allowed logo image types and maximum size', () => {
    const { service } = setup();
    const validPng = new File([new Uint8Array([1, 2, 3])], 'logo.png', { type: 'image/png' });
    const invalidSvg = new File(['<svg></svg>'], 'logo.svg', { type: 'image/svg+xml' });
    const emptyFile = new File([], 'empty.png', { type: 'image/png' });
    const tooLarge = new File([new Uint8Array(MAX_SHOP_LOGO_BYTES + 1)], 'huge.png', { type: 'image/png' });

    expect(service.validateLogoFile(validPng)).toBeNull();
    expect(service.validateLogoFile(invalidSvg)).toBe('shops.invoiceFormat.errors.logoUnsupported');
    expect(service.validateLogoFile(emptyFile)).toBe('shops.invoiceFormat.errors.logoRequired');
    expect(service.validateLogoFile(tooLarge)).toBe('shops.invoiceFormat.errors.logoTooLarge');
  });

  it('caches and restores saved shop format scoped per user and shop', () => {
    const { service } = setup();
    const saved = { ...defaultShopInvoiceFormat('shop-1'), template: 'CompactA5' as const, accentColor: '#047857' };

    service.cacheFormat('user-1', 'shop-1', saved);

    expect(service.readCachedFormat('user-1', 'shop-1')?.template).toBe('CompactA5');
    expect(service.readCachedFormat('user-2', 'shop-1')).toBeNull();
  });

  it('reuses cached logo blob by version and falls back to null on timeout', () => {
    vi.useFakeTimers();
    try {
      const { service, http, context } = setup();
      context.initialize({ userId: 'user-1', shopId: 'shop-1' });
      const createObjectURL = vi.spyOn(URL, 'createObjectURL').mockReturnValue('blob:logo-1');

      let firstUrl: string | null = null;
      service
        .fetchLogoObjectUrl('shop-1', undefined, { cacheVersion: 'v1', timeoutMs: 1_000 })
        .subscribe((url) => (firstUrl = url));
      http.expectOne(SHOP_ENDPOINTS.invoiceFormatLogo('shop-1')).flush(
        new Blob([new Uint8Array([1, 2, 3])], { type: 'image/png' }),
        { headers: { ETag: '"etag-1"' } },
      );
      expect(firstUrl).toBe('blob:logo-1');

      let secondUrl: string | null = null;
      service
        .fetchLogoObjectUrl('shop-1', undefined, { cacheVersion: 'v1', timeoutMs: 1_000 })
        .subscribe((url) => (secondUrl = url));
      http.expectNone(SHOP_ENDPOINTS.invoiceFormatLogo('shop-1'));
      expect(secondUrl).toBe('blob:logo-1');

      let timedOutUrl: string | null | undefined;
      service
        .fetchLogoObjectUrl('shop-1', undefined, { cacheVersion: 'v2', timeoutMs: 500 })
        .subscribe((url) => (timedOutUrl = url));
      const slowReq = http.expectOne(SHOP_ENDPOINTS.invoiceFormatLogo('shop-1'));
      expect(slowReq.request.headers.get('If-None-Match')).toBe('"etag-1"');
      vi.advanceTimersByTime(600);
      expect(timedOutUrl).toBeNull();
      expect(createObjectURL).toHaveBeenCalledTimes(2);
      http.verify();
    } finally {
      vi.useRealTimers();
    }
  });

  it('stores and consumes a one-shot post-create warning per user and shop', () => {
    const { service } = setup();

    service.recordPostCreateWarning('user-1', 'shop-1', 'shops.invoiceFormat.errors.postCreateLogoFailed');
    expect(service.consumePostCreateWarning('user-2', 'shop-1')).toBeNull();
    expect(service.consumePostCreateWarning('user-1', 'shop-1')).toBe(
      'shops.invoiceFormat.errors.postCreateLogoFailed',
    );
    expect(service.consumePostCreateWarning('user-1', 'shop-1')).toBeNull();
  });
});
