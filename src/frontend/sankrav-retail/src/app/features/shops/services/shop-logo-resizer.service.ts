import { Injectable, inject } from '@angular/core';
import type Compressor from 'compressorjs';

import {
  ALLOWED_SHOP_LOGO_MIME_TYPES,
  MAX_SHOP_LOGO_UPLOAD_BYTES,
  SHOP_LOGO_MAX_HEIGHT_PX,
  SHOP_LOGO_MAX_WIDTH_PX,
  SHOP_LOGO_RESIZE_QUALITY,
} from './shop-invoice-format.models';
import { ShopInvoiceFormatService } from './shop-invoice-format.service';

export type PreparedShopLogoResult =
  | { readonly ok: true; readonly file: File }
  | { readonly ok: false; readonly errorKey: string };

interface CompressionAttempt {
  readonly maxWidth: number;
  readonly maxHeight: number;
  readonly quality: number;
  readonly mimeType: string;
}

const EXTENSION_BY_MIME: Record<string, string> = {
  'image/png': '.png',
  'image/jpeg': '.jpg',
  'image/webp': '.webp',
};

function buildCompressionAttempts(mimeType: string): readonly CompressionAttempt[] {
  if (mimeType === 'image/png') {
    return [
      { maxWidth: SHOP_LOGO_MAX_WIDTH_PX, maxHeight: SHOP_LOGO_MAX_HEIGHT_PX, quality: SHOP_LOGO_RESIZE_QUALITY, mimeType: 'image/png' },
      { maxWidth: SHOP_LOGO_MAX_WIDTH_PX, maxHeight: SHOP_LOGO_MAX_HEIGHT_PX, quality: SHOP_LOGO_RESIZE_QUALITY, mimeType: 'image/webp' },
      { maxWidth: 384, maxHeight: 192, quality: SHOP_LOGO_RESIZE_QUALITY, mimeType: 'image/png' },
      { maxWidth: 384, maxHeight: 192, quality: 0.72, mimeType: 'image/webp' },
      { maxWidth: 256, maxHeight: 128, quality: SHOP_LOGO_RESIZE_QUALITY, mimeType: 'image/png' },
      { maxWidth: 256, maxHeight: 128, quality: 0.65, mimeType: 'image/webp' },
      { maxWidth: 192, maxHeight: 96, quality: SHOP_LOGO_RESIZE_QUALITY, mimeType: 'image/png' },
    ];
  }

  return [
    { maxWidth: SHOP_LOGO_MAX_WIDTH_PX, maxHeight: SHOP_LOGO_MAX_HEIGHT_PX, quality: SHOP_LOGO_RESIZE_QUALITY, mimeType },
    { maxWidth: SHOP_LOGO_MAX_WIDTH_PX, maxHeight: SHOP_LOGO_MAX_HEIGHT_PX, quality: 0.72, mimeType },
    { maxWidth: SHOP_LOGO_MAX_WIDTH_PX, maxHeight: SHOP_LOGO_MAX_HEIGHT_PX, quality: 0.58, mimeType },
    { maxWidth: 384, maxHeight: 192, quality: 0.72, mimeType },
    { maxWidth: 256, maxHeight: 128, quality: 0.65, mimeType },
    { maxWidth: 192, maxHeight: 96, quality: 0.55, mimeType },
  ];
}

function renameForMimeType(fileName: string, mimeType: string): string {
  const ext = EXTENSION_BY_MIME[mimeType];
  if (!ext) {
    return fileName;
  }
  const base = fileName.replace(/\.[^.]+$/, '') || 'logo';
  return `${base}${ext}`;
}

@Injectable({ providedIn: 'root' })
export class ShopLogoResizerService {
  private readonly formatService = inject(ShopInvoiceFormatService);

  async prepareForUpload(file: File): Promise<PreparedShopLogoResult> {
    const initialError = this.formatService.validateLogoFile(file);
    if (initialError) {
      return { ok: false, errorKey: initialError };
    }

    const { default: CompressorCtor } = await import('compressorjs');
    const attempts = buildCompressionAttempts(file.type.toLowerCase());

    for (const attempt of attempts) {
      let candidate: File | null;
      try {
        candidate = await this.compressOnce(CompressorCtor, file, attempt);
      } catch {
        return { ok: false, errorKey: 'shops.invoiceFormat.errors.logoUnsupported' };
      }

      if (
        candidate !== null &&
        candidate.size > 0 &&
        candidate.size <= MAX_SHOP_LOGO_UPLOAD_BYTES &&
        ALLOWED_SHOP_LOGO_MIME_TYPES.includes(candidate.type.toLowerCase())
      ) {
        return { ok: true, file: candidate };
      }
    }

    return { ok: false, errorKey: 'shops.invoiceFormat.errors.logoResizeFailed' };
  }

  private compressOnce(
    CompressorCtor: typeof Compressor,
    file: File,
    attempt: CompressionAttempt,
  ): Promise<File | null> {
    return new Promise<File | null>((resolve, reject) => {
      CompressorCtor.create(file, {
        strict: false,
        checkOrientation: true,
        retainExif: false,
        maxWidth: attempt.maxWidth,
        maxHeight: attempt.maxHeight,
        quality: attempt.quality,
        mimeType: attempt.mimeType,
        convertSize: Infinity,
        success: (result) => {
          if (result === file) {
            resolve(null);
            return;
          }
          const blob: Blob = result;
          const outputMime = (blob.type || attempt.mimeType).toLowerCase();
          const outputName = renameForMimeType(file.name, outputMime);
          const output =
            result instanceof File && result.name === outputName && result.type.toLowerCase() === outputMime
              ? result
              : new File([blob], outputName, { type: outputMime, lastModified: file.lastModified });
          resolve(output);
        },
        error: (err) => reject(err),
      });
    });
  }
}
