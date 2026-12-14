import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { of } from 'rxjs';
import { afterEach, describe, expect, it, vi } from 'vitest';

import { ShopContextService } from '../../../../core/context/shop-context.service';
import { LocalizationService } from '../../../../core/i18n/localization.service';
import { AppReloadService } from '../../../../core/services/app-reload.service';
import { defaultShopInvoiceFormat } from '../../services/shop-invoice-format.models';
import { ShopInvoiceFormatService } from '../../services/shop-invoice-format.service';
import {
  type PreparedShopLogoResult,
  ShopLogoResizerService,
} from '../../services/shop-logo-resizer.service';
import { ShopInvoiceFormatEditorComponent } from './shop-invoice-format-editor.component';

function setupEditor(prepareImpl: () => Promise<PreparedShopLogoResult>) {
  const prepareForUpload = vi.fn().mockImplementation(prepareImpl);
  const uploadLogo = vi.fn().mockReturnValue(
    of({ ...defaultShopInvoiceFormat('shop-1'), version: 2, hasLogo: true }),
  );
  const get = vi.fn().mockReturnValue(of(defaultShopInvoiceFormat('shop-1')));

  TestBed.configureTestingModule({
    imports: [
      ShopInvoiceFormatEditorComponent,
      TranslocoTestingModule.forRoot({ langs: { 'en-IN': {} }, translocoConfig: { defaultLang: 'en-IN' } }),
    ],
    providers: [
      provideHttpClient(),
      provideHttpClientTesting(),
      { provide: AppReloadService, useValue: { restartAtAppRoot: vi.fn() } },
      {
        provide: LocalizationService,
        useValue: { currentLanguage: signal('en-IN'), translate: (key: string) => key },
      },
      { provide: ShopLogoResizerService, useValue: { prepareForUpload } },
      {
        provide: ShopInvoiceFormatService,
        useValue: {
          get,
          uploadLogo,
          fetchLogoObjectUrl: vi.fn().mockReturnValue(of(null)),
        },
      },
    ],
  });

  const fixture = TestBed.createComponent(ShopInvoiceFormatEditorComponent);
  return { fixture, prepareForUpload, uploadLogo };
}

function fileChangeEvent(file: File): Event {
  return { target: { files: [file], value: 'logo.png' } } as unknown as Event;
}

describe('ShopInvoiceFormatEditorComponent (resize and upload)', () => {
  afterEach(() => {
    vi.restoreAllMocks();
    TestBed.resetTestingModule();
  });

  it('emits the client-resized logo file in draft mode instead of the raw original', async () => {
    const raw = new File([new Uint8Array(50_000)], 'raw.png', { type: 'image/png' });
    const resized = new File([new Uint8Array(500)], 'raw.png', { type: 'image/png' });
    const { fixture, prepareForUpload } = setupEditor(() => Promise.resolve({ ok: true, file: resized }));
    fixture.componentRef.setInput('draftMode', true);
    fixture.componentRef.setInput('initialDraft', defaultShopInvoiceFormat(''));
    fixture.detectChanges();

    const emitted: Array<File | null> = [];
    const busyStates: boolean[] = [];
    fixture.componentInstance.logoFileChange.subscribe((value) => emitted.push(value));
    fixture.componentInstance.logoBusyChange.subscribe((value) => busyStates.push(value));

    await fixture.componentInstance.onLogoFileSelected(fileChangeEvent(raw));

    expect(prepareForUpload).toHaveBeenCalledWith(raw);
    expect(emitted).toEqual([resized]);
    expect(busyStates).toEqual([true, false]);
    expect(fixture.componentInstance.uploadingLogo()).toBe(false);
  });

  it('uploads the client-resized logo file in live settings mode', async () => {
    const raw = new File([new Uint8Array(50_000)], 'raw.png', { type: 'image/png' });
    const resized = new File([new Uint8Array(500)], 'raw.png', { type: 'image/png' });
    const { fixture, uploadLogo } = setupEditor(() => Promise.resolve({ ok: true, file: resized }));
    const context = TestBed.inject(ShopContextService);
    context.initialize({ userId: 'user-1', shopId: 'shop-1' });
    fixture.componentRef.setInput('shopId', 'shop-1');
    fixture.detectChanges();

    await fixture.componentInstance.onLogoFileSelected(fileChangeEvent(raw));

    expect(uploadLogo).toHaveBeenCalledWith(expect.objectContaining({ shopId: 'shop-1' }), 'shop-1', resized, 0);
    expect(fixture.componentInstance.uploadingLogo()).toBe(false);
  });

  it('shows logoResizeFailed and does not apply or upload when client resize cannot reach 190 KB', async () => {
    const raw = new File([new Uint8Array(500_000)], 'dense.png', { type: 'image/png' });
    const { fixture, uploadLogo } = setupEditor(() =>
      Promise.resolve({ ok: false, errorKey: 'shops.invoiceFormat.errors.logoResizeFailed' }),
    );
    fixture.componentRef.setInput('draftMode', true);
    fixture.componentRef.setInput('initialDraft', defaultShopInvoiceFormat(''));
    fixture.detectChanges();

    const emitted: Array<File | null> = [];
    fixture.componentInstance.logoFileChange.subscribe((value) => emitted.push(value));

    await fixture.componentInstance.onLogoFileSelected(fileChangeEvent(raw));

    expect(fixture.componentInstance.logoErrorKey()).toBe('shops.invoiceFormat.errors.logoResizeFailed');
    expect(fixture.componentInstance.logoUrl()).toBeNull();
    expect(fixture.componentInstance.draft().hasLogo).toBe(false);
    expect(emitted).toEqual([]);
    expect(uploadLogo).not.toHaveBeenCalled();
    expect(fixture.componentInstance.uploadingLogo()).toBe(false);
  });
});

describe('ShopInvoiceFormatEditorComponent (context change during resize)', () => {
  afterEach(() => {
    vi.restoreAllMocks();
    TestBed.resetTestingModule();
  });

  it('drops the resized logo when the shop input changes mid-resize', async () => {
    let resolveResize!: (value: PreparedShopLogoResult) => void;
    const raw = new File([new Uint8Array(50_000)], 'raw.png', { type: 'image/png' });
    const resized = new File([new Uint8Array(500)], 'raw.png', { type: 'image/png' });
    const { fixture, uploadLogo } = setupEditor(
      () => new Promise<PreparedShopLogoResult>((resolve) => (resolveResize = resolve)),
    );
    const context = TestBed.inject(ShopContextService);
    context.initialize({ userId: 'user-1', shopId: 'shop-1' });
    fixture.componentRef.setInput('shopId', 'shop-1');
    fixture.detectChanges();

    const selection = fixture.componentInstance.onLogoFileSelected(fileChangeEvent(raw));
    expect(fixture.componentInstance.uploadingLogo()).toBe(true);

    fixture.componentRef.setInput('shopId', 'shop-2');
    fixture.detectChanges();
    resolveResize({ ok: true, file: resized });
    await selection;

    expect(uploadLogo).not.toHaveBeenCalled();
    expect(fixture.componentInstance.logoUrl()).toBeNull();
    expect(fixture.componentInstance.uploadingLogo()).toBe(false);
  });

  it('drops the resized logo when the active scope changes mid-resize', async () => {
    let resolveResize!: (value: PreparedShopLogoResult) => void;
    const raw = new File([new Uint8Array(50_000)], 'raw.png', { type: 'image/png' });
    const resized = new File([new Uint8Array(500)], 'raw.png', { type: 'image/png' });
    const { fixture, uploadLogo } = setupEditor(
      () => new Promise<PreparedShopLogoResult>((resolve) => (resolveResize = resolve)),
    );
    const context = TestBed.inject(ShopContextService);
    context.initialize({ userId: 'user-1', shopId: 'shop-1' });
    fixture.componentRef.setInput('shopId', 'shop-1');
    fixture.detectChanges();

    const selection = fixture.componentInstance.onLogoFileSelected(fileChangeEvent(raw));
    context.transition({ userId: 'user-1', shopId: 'shop-2' }, 'scope', () => undefined);
    resolveResize({ ok: true, file: resized });
    await selection;

    expect(uploadLogo).not.toHaveBeenCalled();
    expect(fixture.componentInstance.logoUrl()).toBeNull();
    expect(fixture.componentInstance.uploadingLogo()).toBe(false);
  });
});
