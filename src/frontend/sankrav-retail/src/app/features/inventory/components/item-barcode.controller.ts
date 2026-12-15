import { signal } from '@angular/core';
import type { FormControl } from '@angular/forms';
import { firstValueFrom } from 'rxjs';

import type { BarcodeDetection } from '../../../core/services/barcode-detector.service';
import type { OperatingAccessHintService } from '../../billing/status/operating-access-hint.service';
import type { InventoryService } from '../services/inventory.service';

export interface ItemBarcodeControllerOptions {
  readonly barcodeControl: FormControl<string>;
  readonly inventoryService: InventoryService;
  readonly alwaysConfirmReplace: boolean;
  readonly definitionAccess?: OperatingAccessHintService;
}

export class ItemBarcodeController {
  readonly generating = signal(false);
  readonly generateError = signal('');
  readonly replaceConfirmVisible = signal(false);
  readonly isScannerOpen = signal(false);
  private pendingGeneratedBarcode: string | null = null;

  constructor(private readonly options: ItemBarcodeControllerOptions) {}

  async generate(): Promise<void> {
    if (this.generating()) {
      return;
    }

    const currentBarcode = this.options.barcodeControl.value.trim();
    const access = this.options.definitionAccess;
    const scope = access ? access.scope() : null;
    this.generating.set(true);
    this.generateError.set('');
    try {
      const result = await firstValueFrom(this.options.inventoryService.generateItemBarcode());
      if (access && scope !== access.scope()) {
        return;
      }
      if (this.options.alwaysConfirmReplace || currentBarcode) {
        this.pendingGeneratedBarcode = result.barcode;
        this.replaceConfirmVisible.set(true);
      } else {
        this.options.barcodeControl.setValue(result.barcode);
      }
    } catch (error) {
      const message = access
        ? (access.creationError(error, scope, 'inventory.generateBarcodeError') ?? '')
        : 'inventory.generateBarcodeError';
      this.generateError.set(message);
    } finally {
      this.generating.set(false);
    }
  }

  confirmReplace(): void {
    if (this.pendingGeneratedBarcode) {
      this.options.barcodeControl.setValue(this.pendingGeneratedBarcode);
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
    this.options.barcodeControl.setValue(barcode);
    this.options.barcodeControl.markAsTouched();
    this.isScannerOpen.set(false);
  }
}
