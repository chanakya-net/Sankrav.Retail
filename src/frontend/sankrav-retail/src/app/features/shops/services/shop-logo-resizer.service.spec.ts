import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import type Compressor from 'compressorjs';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

import {
  MAX_SHOP_LOGO_BYTES,
  MAX_SHOP_LOGO_UPLOAD_BYTES,
  SHOP_LOGO_MAX_HEIGHT_PX,
  SHOP_LOGO_MAX_WIDTH_PX,
  SHOP_LOGO_RESIZE_QUALITY,
} from './shop-invoice-format.models';
import { ShopLogoResizerService } from './shop-logo-resizer.service';

const compressorCreateMock = vi.fn<(file: File | Blob, options?: Compressor.Options) => unknown>();

vi.mock('compressorjs', () => ({
  default: {
    create: (file: File | Blob, options?: Compressor.Options) => compressorCreateMock(file, options),
  },
}));

function setupResizer(): ShopLogoResizerService {
  TestBed.configureTestingModule({
    providers: [provideHttpClient(), provideHttpClientTesting()],
  });
  return TestBed.inject(ShopLogoResizerService);
}

function mockCompressedBlob(sizeBytes: number, type: string) {
  return (_file: File | Blob, options?: Compressor.Options) => {
    options?.success?.call({} as Compressor, new Blob([new Uint8Array(sizeBytes)], { type }) as File);
    return {};
  };
}

describe('ShopLogoResizerService (resize success)', () => {
  beforeEach(() => compressorCreateMock.mockReset());
  afterEach(() => TestBed.resetTestingModule());

  it('resizes valid logos within the 190 KB upload cap on the first pass', async () => {
    const service = setupResizer();
    const source = new File([new Uint8Array(1024)], 'brand.png', { type: 'image/png' });
    compressorCreateMock.mockImplementation(mockCompressedBlob(16, 'image/png'));

    const result = await service.prepareForUpload(source);

    expect(compressorCreateMock).toHaveBeenCalledTimes(1);
    expect(compressorCreateMock).toHaveBeenCalledWith(
      source,
      expect.objectContaining({
        strict: false,
        checkOrientation: true,
        retainExif: false,
        maxWidth: SHOP_LOGO_MAX_WIDTH_PX,
        maxHeight: SHOP_LOGO_MAX_HEIGHT_PX,
        quality: SHOP_LOGO_RESIZE_QUALITY,
        mimeType: 'image/png',
        convertSize: Infinity,
      }),
    );
    expect(result.ok).toBe(true);
    if (result.ok) {
      expect(result.file).toBeInstanceOf(File);
      expect(result.file.name).toBe('brand.png');
      expect(result.file.size).toBeLessThanOrEqual(MAX_SHOP_LOGO_UPLOAD_BYTES);
    }
  });

  it('falls back to WebP and renames the file when the first PNG pass exceeds 190 KB', async () => {
    const service = setupResizer();
    const source = new File([new Uint8Array(500_000)], 'brand.png', { type: 'image/png' });
    compressorCreateMock
      .mockImplementationOnce(mockCompressedBlob(MAX_SHOP_LOGO_UPLOAD_BYTES + 1, 'image/png'))
      .mockImplementationOnce(mockCompressedBlob(40_000, 'image/webp'));

    const result = await service.prepareForUpload(source);

    expect(compressorCreateMock).toHaveBeenCalledTimes(2);
    expect(result.ok).toBe(true);
    if (result.ok) {
      expect(result.file.name).toBe('brand.webp');
      expect(result.file.type).toBe('image/webp');
      expect(result.file.size).toBe(40_000);
    }
  });
});

describe('ShopLogoResizerService (rejection paths)', () => {
  beforeEach(() => compressorCreateMock.mockReset());
  afterEach(() => TestBed.resetTestingModule());

  it('treats result === file from compressorjs as a failure and never returns the original file', async () => {
    const service = setupResizer();
    const source = new File([new Uint8Array(1024)], 'brand.png', { type: 'image/png' });
    compressorCreateMock.mockImplementation((file, options) => {
      options?.success?.call({} as Compressor, file as File);
      return {};
    });

    const result = await service.prepareForUpload(source);

    expect(result).toEqual({ ok: false, errorKey: 'shops.invoiceFormat.errors.logoResizeFailed' });
  });

  it('returns logoResizeFailed when the image cannot be reduced within 190 KB', async () => {
    const service = setupResizer();
    const source = new File([new Uint8Array(500_000)], 'dense.jpg', { type: 'image/jpeg' });
    compressorCreateMock.mockImplementation(mockCompressedBlob(MAX_SHOP_LOGO_UPLOAD_BYTES + 10, 'image/jpeg'));

    const result = await service.prepareForUpload(source);

    expect(result).toEqual({ ok: false, errorKey: 'shops.invoiceFormat.errors.logoResizeFailed' });
  });

  it('rejects files over the 10 MB UI limit without invoking the compressor', async () => {
    const service = setupResizer();
    const oversized = new File([new Uint8Array(MAX_SHOP_LOGO_BYTES + 1)], 'huge.png', { type: 'image/png' });

    const result = await service.prepareForUpload(oversized);

    expect(result).toEqual({ ok: false, errorKey: 'shops.invoiceFormat.errors.logoTooLarge' });
    expect(compressorCreateMock).not.toHaveBeenCalled();
  });

  it('returns logoUnsupported when client-side image decoding fails', async () => {
    const service = setupResizer();
    const corrupt = new File([new Uint8Array([1, 2, 3])], 'corrupt.png', { type: 'image/png' });
    compressorCreateMock.mockImplementation((_file, options) => {
      options?.error?.call({} as Compressor, new Error('Failed to load the image.'));
      return {};
    });

    const result = await service.prepareForUpload(corrupt);

    expect(result).toEqual({ ok: false, errorKey: 'shops.invoiceFormat.errors.logoUnsupported' });
  });
});
