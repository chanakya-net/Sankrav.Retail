import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { SHOP_ENDPOINTS } from '../../../core/auth/auth.constants';
import type { AccessScopeResult } from '../../../core/auth/auth.models';
import { AuthService } from '../../../core/auth/auth.service';
import type { ShopDetails } from './shop.service';
import { POST_CREATE_WRITE_TIMEOUT_MS, ShopService } from './shop.service';
import { ScopeMismatchError } from '../../../core/context/scoped-request';
import { EXPLICIT_ACCESS_TOKEN } from '../../../core/interceptors/auth.interceptor';
import {
  defaultShopInvoiceFormat,
  toUpdateInvoiceFormatRequest,
} from './shop-invoice-format.models';
import { ShopInvoiceFormatService } from './shop-invoice-format.service';

// eslint-disable-next-line max-lines-per-function -- Keep Vitest registration order and the shared suite scope intact.
describe('ShopService', () => {
  const identity = { userId: 'user-1', sessionId: 'session-1' };
  const authService = {
    session: vi.fn<() => { activeShopId: string | null }>(() => ({ activeShopId: 'shop-1' })),
    applyAuthResult: vi.fn<AuthService['applyAuthResult']>(),
    applyAccessScope: vi.fn<AuthService['applyAccessScope']>(),
    sessionIdentity: vi.fn<AuthService['sessionIdentity']>(),
  };

  function setup(): { service: ShopService; http: HttpTestingController } {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: AuthService, useValue: authService },
      ],
    });

    return {
      service: TestBed.inject(ShopService),
      http: TestBed.inject(HttpTestingController),
    };
  }

  beforeEach(() => {
    authService.applyAuthResult.mockReset();
    authService.applyAccessScope.mockReset().mockReturnValue(true);
    authService.sessionIdentity.mockReset().mockReturnValue(identity);
  });

  afterEach(() => {
    TestBed.resetTestingModule();
  });

  it('loads selected shop details', () => {
    const { service, http } = setup();

    service.getShopDetails('shop-1').subscribe((details) => {
      expect(details.shopId).toBe('shop-1');
      expect(details.name).toBe('Main');
    });

    const request = http.expectOne(SHOP_ENDPOINTS.details('shop-1'));
    expect(request.request.method).toBe('GET');
    request.flush({
      shopId: 'shop-1',
      name: 'Main',
      address: '42 MG Road',
      city: 'Bengaluru',
      state: 'Karnataka',
      pincode: '560001',
      contactPerson: null,
      mobileNumber: null,
      gstNumber: null,
    });

    http.verify();
  });

  it('sends update request for selected shop', () => {
    const { service, http } = setup();

    service.updateShop('shop-1', {
      name: 'Main',
      address: '42 MG Road',
      city: 'Bengaluru',
      state: 'Karnataka',
      pincode: '560001',
      contactPerson: 'Chandra',
      mobileNumber: '9876543210',
      gstNumber: '27AAPFU0939F1ZV',
    }).subscribe((response) => {
      expect(response.shopId).toBe('shop-1');
      expect(response.address).toBe('42 MG Road');
    });

    const request = http.expectOne(SHOP_ENDPOINTS.update('shop-1'));
    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual({
      name: 'Main',
      address: '42 MG Road',
      city: 'Bengaluru',
      state: 'Karnataka',
      pincode: '560001',
      contactPerson: 'Chandra',
      mobileNumber: '9876543210',
      gstNumber: '27AAPFU0939F1ZV',
    });
    request.flush({
      shopId: 'shop-1',
      name: 'Main',
      address: '42 MG Road',
      city: 'Bengaluru',
      state: 'Karnataka',
      pincode: '560001',
      contactPerson: 'Chandra',
      mobileNumber: '9876543210',
      gstNumber: '27AAPFU0939F1ZV',
    });

    http.verify();
  });

  it('switches the active shop and adopts the reissued access scope', () => {
    const { service, http } = setup();

    const scope: AccessScopeResult = {
      accessToken: 'token-for-shop-2',
      accessTokenExpiresAt: new Date(Date.now() + 60_000).toISOString(),
      activeShopId: 'shop-2',
      scopeVersion: 4,
      shops: [
        { shopId: 'shop-1', shopName: 'Main', role: 'Owner', isDefault: true, lastUsedAt: null },
        { shopId: 'shop-2', shopName: 'Second', role: 'Manager', isDefault: false, lastUsedAt: null },
      ],
    };

    service.switchActiveShop('shop-2').subscribe();

    const request = http.expectOne(SHOP_ENDPOINTS.switch);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ shopId: 'shop-2' });
    request.flush(scope);

    // Only the device session the switch was requested from may adopt its answer.
    expect(authService.applyAccessScope).toHaveBeenCalledWith(scope, identity);

    http.verify();
  });

  it('reports a switch as failed when its answer can no longer be installed', () => {
    const { service, http } = setup();
    authService.applyAccessScope.mockReturnValue(false);
    let failed: unknown;

    service.switchActiveShop('shop-2').subscribe({ error: (error: unknown) => (failed = error) });
    http.expectOne(SHOP_ENDPOINTS.switch).flush({
      accessToken: 'late-token',
      accessTokenExpiresAt: new Date(Date.now() + 60_000).toISOString(),
      activeShopId: 'shop-2',
      scopeVersion: 3,
      shops: [],
    });

    expect(failed).toBeInstanceOf(ScopeMismatchError);
    http.verify();
  });

  it('sends selected shop bank details update request', () => {
    const { service, http } = setup();

    const shopDetailsResponse: ShopDetails = {
      shopId: 'shop-1',
      name: 'Main',
      address: '42 MG Road',
      city: 'Bengaluru',
      state: 'Karnataka',
      pincode: '560001',
      contactPerson: null,
      mobileNumber: null,
      gstNumber: null,
      bankName: 'SBI',
      bankAccountNumber: '123456789012',
      bankAccountType: 'Savings',
      ifscCode: 'SBIN0001234',
      accountHolderName: 'Chandra Kumar',
    };

    service.updateBankDetails('shop-1', {
      bankName: 'SBI',
      accountNumber: '123456789012',
      accountType: 'Savings',
      ifscCode: 'SBIN0001234',
      accountHolderName: 'Chandra Kumar',
    }).subscribe((response) => {
      expect(response.bankName).toBe('SBI');
      expect(response.bankAccountNumber).toBe('123456789012');
    });

    const request = http.expectOne(`${SHOP_ENDPOINTS.details('shop-1')}/bank-details`);
    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual({
      bankName: 'SBI',
      accountNumber: '123456789012',
      accountType: 'Savings',
      ifscCode: 'SBIN0001234',
      accountHolderName: 'Chandra Kumar',
    });
    request.flush(shopDetailsResponse);

    http.verify();
  });

  it('declares the shop tax profile and returns the saved details', () => {
    const { service, http } = setup();
    const saved: ShopDetails = {
      shopId: 'shop-1',
      name: 'Main',
      address: '42 MG Road',
      city: 'Pune',
      state: 'Maharashtra',
      pincode: '411001',
      contactPerson: null,
      mobileNumber: null,
      gstNumber: '27AAPFU0939F1ZV',
      bankName: null,
      bankAccountNumber: null,
      bankAccountType: null,
      ifscCode: null,
      accountHolderName: null,
      taxProfile: {
        legalName: 'Main Traders LLP',
        stateCode: '27',
        taxRegime: 'Regular',
        invoiceSeriesCode: 'B',
        eInvoiceStatus: 'BelowThreshold',
        eInvoiceAttestedAt: '2026-11-03T05:30:00Z',
      },
    };

    service
      .updateTaxProfile('shop-1', {
        legalName: 'Main Traders LLP',
        stateCode: '27',
        taxRegime: 'Regular',
        gstNumber: '27AAPFU0939F1ZV',
        invoiceSeriesCode: 'B',
        eInvoiceStatus: 'BelowThreshold',
      })
      .subscribe((response) => {
        expect(response.taxProfile?.taxRegime).toBe('Regular');
        expect(response.taxProfile?.invoiceSeriesCode).toBe('B');
      });

    const request = http.expectOne(SHOP_ENDPOINTS.taxProfile('shop-1'));
    expect(request.request.url).toBe(`${SHOP_ENDPOINTS.details('shop-1')}/tax-profile`);
    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual({
      legalName: 'Main Traders LLP',
      stateCode: '27',
      taxRegime: 'Regular',
      gstNumber: '27AAPFU0939F1ZV',
      invoiceSeriesCode: 'B',
      eInvoiceStatus: 'BelowThreshold',
    });
    request.flush(saved);

    http.verify();
  });

  it('sends the tax profile and preserves first-shop intent across retries', () => {
    authService.session.mockReturnValueOnce({ activeShopId: null });
    const { service, http } = setup();

    service
      .createShop({
        name: 'Main',
        address: '42 MG Road',
        city: 'Pune',
        state: 'Maharashtra',
        pincode: '411001',
        gstNumber: '27AAPFU0939F1ZV',
        taxProfile: {
          legalName: null,
          stateCode: '27',
          taxRegime: 'Composition',
          invoiceSeriesCode: null,
          eInvoiceStatus: null,
        },
      })
      .subscribe();

    const request = http.expectOne(SHOP_ENDPOINTS.create);
    expect(request.request.method).toBe('POST');
    expect(request.request.body.firstShop).toBe(true);
    expect(request.request.body.taxProfile).toEqual({
      legalName: null,
      stateCode: '27',
      taxRegime: 'Composition',
      invoiceSeriesCode: null,
      eInvoiceStatus: null,
    });
    expect(request.request.body.gstNumber).toBe('27AAPFU0939F1ZV');
    request.flush({ accessToken: 'token', expiresAt: '2026-11-03T06:00:00Z', activeShopId: 'shop-1' });

    http.verify();
  });

  it('persists initial invoice format and logo before adopting the new shop scope', () => {
    const { service, http } = setup();
    const formatService = TestBed.inject(ShopInvoiceFormatService);
    const recordWarning = vi.spyOn(formatService, 'recordPostCreateWarning');
    const clearWarning = vi.spyOn(formatService, 'clearPostCreateWarning');
    const events: string[] = [];
    authService.applyAccessScope.mockImplementation(() => {
      events.push('applyAccessScope');
      return true;
    });

    const formatRequest = toUpdateInvoiceFormatRequest(
      { ...defaultShopInvoiceFormat(''), normalTemplate: 'ModernA4' },
      0,
    );
    const logoFile = new File([new Uint8Array([0x89, 0x50, 0x4e, 0x47])], 'logo.png', {
      type: 'image/png',
    });

    let completed = false;
    service
      .createShop(
        {
          name: 'Main',
          address: '42 MG Road',
          city: 'Pune',
          state: 'Maharashtra',
          pincode: '411001',
        },
        formatRequest,
        logoFile,
      )
      .subscribe({ complete: () => (completed = true) });

    const createReq = http.expectOne(SHOP_ENDPOINTS.create);
    createReq.flush({
      accessToken: 'new-shop-token',
      accessTokenExpiresAt: new Date(Date.now() + 60_000).toISOString(),
      activeShopId: 'shop-new',
      scopeVersion: 2,
      shops: [],
    });

    expect(authService.applyAccessScope).not.toHaveBeenCalled();
    expect(recordWarning).toHaveBeenCalledWith(
      'user-1',
      'shop-new',
      'shops.invoiceFormat.errors.postCreateBothFailed',
    );

    const formatReq = http.expectOne(SHOP_ENDPOINTS.invoiceFormat('shop-new'));
    expect(formatReq.request.method).toBe('PUT');
    expect(formatReq.request.context.get(EXPLICIT_ACCESS_TOKEN)).toBe('new-shop-token');
    events.push('formatPut');
    formatReq.flush({ ...defaultShopInvoiceFormat('shop-new'), version: 1, normalTemplate: 'ModernA4' });

    expect(authService.applyAccessScope).not.toHaveBeenCalled();
    expect(recordWarning).toHaveBeenLastCalledWith(
      'user-1',
      'shop-new',
      'shops.invoiceFormat.errors.postCreateLogoFailed',
    );

    const logoReq = http.expectOne(SHOP_ENDPOINTS.invoiceFormatLogo('shop-new'));
    expect(logoReq.request.method).toBe('POST');
    expect(logoReq.request.context.get(EXPLICIT_ACCESS_TOKEN)).toBe('new-shop-token');
    expect((logoReq.request.body as FormData).get('expectedVersion')).toBe('1');
    events.push('logoPost');
    logoReq.flush({ ...defaultShopInvoiceFormat('shop-new'), version: 2, hasLogo: true });

    expect(events).toEqual(['formatPut', 'logoPost', 'applyAccessScope']);
    expect(clearWarning).toHaveBeenCalledWith('user-1', 'shop-new');
    expect(completed).toBe(true);
    http.verify();
  });

  it('records a post-create warning before uploading and keeps it when logo upload fails', () => {
    const { service, http } = setup();
    const formatService = TestBed.inject(ShopInvoiceFormatService);
    const recordWarning = vi.spyOn(formatService, 'recordPostCreateWarning');
    const clearWarning = vi.spyOn(formatService, 'clearPostCreateWarning');
    const logoFile = new File([new Uint8Array([0x89, 0x50, 0x4e, 0x47])], 'logo.png', {
      type: 'image/png',
    });

    service
      .createShop(
        {
          name: 'Main',
          address: '42 MG Road',
          city: 'Pune',
          state: 'Maharashtra',
          pincode: '411001',
        },
        undefined,
        logoFile,
      )
      .subscribe();

    http.expectOne(SHOP_ENDPOINTS.create).flush({
      accessToken: 'new-shop-token',
      accessTokenExpiresAt: new Date(Date.now() + 60_000).toISOString(),
      activeShopId: 'shop-new',
      scopeVersion: 2,
      shops: [],
    });

    expect(recordWarning).toHaveBeenCalledWith(
      'user-1',
      'shop-new',
      'shops.invoiceFormat.errors.postCreateLogoFailed',
    );

    const logoReq = http.expectOne(SHOP_ENDPOINTS.invoiceFormatLogo('shop-new'));
    logoReq.flush({ title: 'ServerError' }, { status: 500, statusText: 'Server Error' });

    expect(clearWarning).not.toHaveBeenCalled();
    expect(authService.applyAccessScope).toHaveBeenCalledTimes(1);
    http.verify();
  });

  it('times out a stalled post-create logo upload, keeps the warning, and still switches into the shop', () => {
    vi.useFakeTimers();
    try {
      const { service, http } = setup();
      const formatService = TestBed.inject(ShopInvoiceFormatService);
      const recordWarning = vi.spyOn(formatService, 'recordPostCreateWarning');
      const clearWarning = vi.spyOn(formatService, 'clearPostCreateWarning');
      const logoFile = new File([new Uint8Array([0x89, 0x50, 0x4e, 0x47])], 'logo.png', {
        type: 'image/png',
      });

      let completed = false;
      service
        .createShop(
          {
            name: 'Main',
            address: '42 MG Road',
            city: 'Pune',
            state: 'Maharashtra',
            pincode: '411001',
          },
          undefined,
          logoFile,
        )
        .subscribe({ complete: () => (completed = true) });

      http.expectOne(SHOP_ENDPOINTS.create).flush({
        accessToken: 'new-shop-token',
        accessTokenExpiresAt: new Date(Date.now() + 60_000).toISOString(),
        activeShopId: 'shop-new',
        scopeVersion: 2,
        shops: [],
      });

      const logoReq = http.expectOne(SHOP_ENDPOINTS.invoiceFormatLogo('shop-new'));
      vi.advanceTimersByTime(POST_CREATE_WRITE_TIMEOUT_MS + 10);

      expect(logoReq.cancelled).toBe(true);
      expect(recordWarning).toHaveBeenCalledWith(
        'user-1',
        'shop-new',
        'shops.invoiceFormat.errors.postCreateLogoFailed',
      );
      expect(clearWarning).not.toHaveBeenCalled();
      expect(authService.applyAccessScope).toHaveBeenCalledTimes(1);
      expect(completed).toBe(true);
      http.verify();
    } finally {
      vi.useRealTimers();
    }
  });
});
