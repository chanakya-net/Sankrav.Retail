import { signal } from '@angular/core';
import type { FormControl } from '@angular/forms';

import type { BarcodeDetection } from '../../../core/services/barcode-detector.service';

export class ItemBarcodeController {
  readonly generating = signal(false);
  readonly generateError = signal('');
  readonly replaceConfirmVisible = signal(false);
  readonly isScannerOpen = signal(false);
  private pendingGeneratedBarcode: string | null = null;

  constructor(private readonly barcodeControl: FormControl<string>) {}

  async runGenerate(
    fetchBarcode: () => Promise<string>,
    onBarcode: (barcode: string) => void,
    mapError: (error: unknown) => string,
  ): Promise<void> {
    if (this.generating()) {
      return;
    }

    this.generating.set(true);
    this.generateError.set('');
    try {
      const barcode = await fetchBarcode();
      onBarcode(barcode);
    } catch (error) {
      this.generateError.set(mapError(error));
    } finally {
      this.generating.set(false);
    }
  }

  stageReplacement(barcode: string): void {
    this.pendingGeneratedBarcode = barcode;
    this.replaceConfirmVisible.set(true);
  }

  applyBarcode(barcode: string): void {
    this.barcodeControl.setValue(barcode);
  }

  confirmReplace(): void {
    if (this.pendingGeneratedBarcode) {
      this.barcodeControl.setValue(this.pendingGeneratedBarcode);
    }
    this.pendingGeneratedBarcode = null;
    this.replaceConfirmVisible.set(false);
  }

  cancelReplace(): void {
    this.pendingGeneratedBarcode = null;
    this.replaceConfirmVisible.set(false);
  }

  openScanner(): void {
    this.isScannerOpen.set(true);
  }

  setScannerVisibility(visible: boolean): void {
    this.isScannerOpen.set(visible);
  }

  applyDetection(detection: BarcodeDetection): void {
    const barcode = detection.value.trim();
    if (!barcode) {
      return;
    }
    this.barcodeControl.setValue(barcode);
    this.barcodeControl.markAsTouched();
    this.isScannerOpen.set(false);
  }
}
