import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

import {
  MAX_SHOP_LOGO_BYTES,
  defaultShopInvoiceFormat,
} from './shop-invoice-format.models';
import { ShopInvoiceFormatService } from './shop-invoice-format.service';

describe('ShopInvoiceFormatService', () => {
  let service: ShopInvoiceFormatService;

  beforeEach(() => {
    const store = new Map<string, string>();
    vi.stubGlobal('localStorage', {
      getItem: (key: string) => store.get(key) ?? null,
      setItem: (key: string, value: string) => store.set(key, value),
      removeItem: (key: string) => store.delete(key),
      clear: () => store.clear(),
    });
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(ShopInvoiceFormatService);
  });

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  it('validates allowed logo image types and maximum size', () => {
    const validPng = new File([new Uint8Array([1, 2, 3])], 'logo.png', { type: 'image/png' });
    const invalidSvg = new File(['<svg></svg>'], 'logo.svg', { type: 'image/svg+xml' });
    const emptyFile = new File([], 'empty.png', { type: 'image/png' });
    const tooLarge = new File([new Uint8Array(MAX_SHOP_LOGO_BYTES + 1)], 'huge.png', {
      type: 'image/png',
    });

    expect(service.validateLogoFile(validPng)).toBeNull();
    expect(service.validateLogoFile(invalidSvg)).toBe('shops.invoiceFormat.errors.logoUnsupported');
    expect(service.validateLogoFile(emptyFile)).toBe('shops.invoiceFormat.errors.logoRequired');
    expect(service.validateLogoFile(tooLarge)).toBe('shops.invoiceFormat.errors.logoTooLarge');
  });

  it('caches and restores saved shop format scoped per user and shop', () => {
    const saved = {
      ...defaultShopInvoiceFormat('shop-1'),
      template: 'CompactA5' as const,
      accentColor: '#047857',
      hasLogo: false,
    };

    service.cacheFormat('user-1', 'shop-1', saved);

    expect(service.readCachedFormat('user-1', 'shop-1')?.template).toBe('CompactA5');
    expect(service.readCachedFormat('user-2', 'shop-1')).toBeNull();
  });
});
