import { FormControl } from '@angular/forms';

import { ItemBarcodeController } from './item-barcode.controller';

describe('ItemBarcodeController', () => {
  it('runs barcode generation once at a time and maps errors', async () => {
    const control = new FormControl('', { nonNullable: true });
    const controller = new ItemBarcodeController(control);
    let resolveBarcode!: (value: string) => void;
    const fetchBarcode = vi.fn(
      () =>
        new Promise<string>((resolve) => {
          resolveBarcode = resolve;
        }),
    );

    const first = controller.runGenerate(
      fetchBarcode,
      (code) => controller.applyBarcode(code),
      () => 'error.key',
    );
    const second = controller.runGenerate(
      fetchBarcode,
      (code) => controller.applyBarcode(code),
      () => 'error.key',
    );
    expect(controller.generating()).toBe(true);
    resolveBarcode('GEN-101');
    await Promise.all([first, second]);

    expect(fetchBarcode).toHaveBeenCalledTimes(1);
    expect(control.value).toBe('GEN-101');
    expect(controller.generating()).toBe(false);

    await controller.runGenerate(
      async () => {
        throw new Error('fail');
      },
      () => undefined,
      () => 'inventory.generateBarcodeError',
    );
    expect(controller.generateError()).toBe('inventory.generateBarcodeError');
  });

  it('stages, confirms, and cancels barcode replacement', () => {
    const control = new FormControl('OLD-001', { nonNullable: true });
    const controller = new ItemBarcodeController(control);

    controller.stageReplacement('NEW-002');
    expect(controller.replaceConfirmVisible()).toBe(true);
    expect(control.value).toBe('OLD-001');

    controller.cancelReplace();
    expect(controller.replaceConfirmVisible()).toBe(false);
    expect(control.value).toBe('OLD-001');

    controller.stageReplacement('NEW-003');
    controller.confirmReplace();
    expect(controller.replaceConfirmVisible()).toBe(false);
    expect(control.value).toBe('NEW-003');
  });

  it('manages scanner visibility and applies trimmed barcode detections', () => {
    const control = new FormControl('', { nonNullable: true });
    const controller = new ItemBarcodeController(control);

    controller.openScanner();
    expect(controller.isScannerOpen()).toBe(true);

    controller.applyDetection({ value: '   ', format: 'code_128', engine: 'native' });
    expect(control.value).toBe('');
    expect(controller.isScannerOpen()).toBe(true);

    controller.applyDetection({ value: '  SCAN-999  ', format: 'code_128', engine: 'native' });
    expect(control.value).toBe('SCAN-999');
    expect(control.touched).toBe(true);
    expect(controller.isScannerOpen()).toBe(false);
  });
});
