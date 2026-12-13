import { LocalizationService } from '../../../../core/i18n/localization.service';
import { TestBed } from '@angular/core/testing';
import { FormControl, Validators } from '@angular/forms';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { describe, expect, it, vi } from 'vitest';

import { CartCheckoutSummaryComponent } from './cart-checkout-summary.component';
import type { SalePreviewDto } from '../../../../features/sales/services/sale.models';
import { requiredValue } from '../../../../../../tests/helpers/required-value';

beforeEach(() => {
  TestBed.configureTestingModule({
    providers: [{ provide: LocalizationService, useValue: { currentLanguage: () => 'en-IN' } }],
  });
});

// eslint-disable-next-line max-lines-per-function -- Keep Vitest registration order and the shared suite scope intact.
describe('CartCheckoutSummaryComponent', () => {
  it('associates sale discount labels and errors with native controls', async () => {
    TestBed.configureTestingModule({
      providers: [{ provide: LocalizationService, useValue: { currentLanguage: () => 'en-IN' } }],
      imports: [
        CartCheckoutSummaryComponent,
        TranslocoTestingModule.forRoot({
          langs: {
            en: {
              sales: {
                newSale: { discounts: { editSale: 'Edit sale discount', percent: 'Percent' } },
              },
            },
          },
          translocoConfig: { availableLangs: ['en'], defaultLang: 'en' },
          preloadLangs: true,
        }),
      ],
    });
    const fixture = TestBed.createComponent(CartCheckoutSummaryComponent);
    fixture.componentInstance.isDiscountEditorOpen = true;
    fixture.componentInstance.saleDiscountError = 'sales.newSale.discounts.fixErrors';
    fixture.componentInstance.instantDiscountTypeOptions = [
      { value: 1, labelKey: 'sales.newSale.discounts.percent' },
    ];
    fixture.componentInstance.saleDiscountType = 1;
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    const controls = [
      root.querySelector<HTMLElement>('select'),
      root.querySelector<HTMLInputElement>('input[type="number"]'),
    ];
    for (const control of controls) {
      expect(control?.id).toBeTruthy();
      expect(root.querySelector(`label[for="${control?.id}"]`)).toBeTruthy();
    }
    const combobox = requiredValue(controls[0]);
    const label = requiredValue(root.querySelector<HTMLLabelElement>(`label[for="${combobox.id}"]`));
    expect(combobox.getAttribute('aria-labelledby')).toBe(label.id);
    expect(label.textContent?.trim()).toBe('Edit sale discount');
    const input = requiredValue(controls[1]);
    expect(root.querySelector(`#${input.getAttribute('aria-describedby')}`)?.textContent).toContain(
      'fixErrors',
    );
  });
  it('shows accepted net revenue cost and profit, and clears them with the preview', () => {
    TestBed.configureTestingModule({
      imports: [
        CartCheckoutSummaryComponent,
        TranslocoTestingModule.forRoot({ langs: { en: {} }, preloadLangs: true }),
      ],
    });
    const fixture = TestBed.createComponent(CartCheckoutSummaryComponent);
    fixture.componentInstance.preview = {
      totalAmount: 236,
      totalTaxableAmount: 200,
      totalTaxAmount: 36,
      totalDiscountAmount: 0,
      saleLevelEligibleSubtotal: 200,
      configuredSaleRule: null,
      infos: [],
      warnings: [],
      lines: [
        {
          economics: {
            netRevenue: 200,
            economicCost: 100,
            grossProfit: 100,
            grossMarginPercent: 50,
            markupPercent: 100,
          },
        } as SalePreviewDto['lines'][number],
      ],
    };
    fixture.detectChanges();
    const text = fixture.nativeElement.querySelector(
      '[data-testid="checkout-economics"]',
    ).textContent;
    expect(text).toContain('200.00');
    expect(text).toContain('100.00');
    expect(fixture.componentInstance.recordedCost).toBe(100);
    expect(fixture.componentInstance.grossProfit).toBe(100);
    fixture.componentRef.setInput('preview', null);
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('[data-testid="checkout-economics"]')).toBeNull();
  });

  it('renders computed totals from preview', () => {
    const preview: SalePreviewDto = {
      totalAmount: 120,
      totalTaxableAmount: 100,
      totalTaxAmount: 20,
      totalDiscountAmount: 5,
      saleLevelEligibleSubtotal: 100,
      configuredSaleRule: null,
      lines: [],
      infos: [],
      warnings: [],
    };

    TestBed.configureTestingModule({
      imports: [
        CartCheckoutSummaryComponent,
        TranslocoTestingModule.forRoot({ langs: { en: {} }, preloadLangs: true }),
      ],
    });

    const fixture = TestBed.createComponent(CartCheckoutSummaryComponent);
    fixture.componentInstance.preview = preview;
    fixture.componentInstance.totalAmount = preview.totalAmount;
    fixture.componentInstance.totalTaxAmount = preview.totalTaxAmount;
    fixture.detectChanges();

    const text = fixture.nativeElement.textContent as string;
    expect(text).toContain('₹100.00');
    expect(text).toContain('₹20.00');
    expect(text).toContain('₹120.00');
  });

  it('emits sale discount events', () => {
    const typeSpy = vi.fn();
    const valueSpy = vi.fn();
    const toggleSpy = vi.fn();

    TestBed.configureTestingModule({
      imports: [
        CartCheckoutSummaryComponent,
        TranslocoTestingModule.forRoot({ langs: { en: {} }, preloadLangs: true }),
      ],
    });

    const fixture = TestBed.createComponent(CartCheckoutSummaryComponent);
    fixture.componentInstance.saleDiscountTypeChanged.subscribe(typeSpy);
    fixture.componentInstance.saleDiscountValueChanged.subscribe(valueSpy);
    fixture.componentInstance.saleDiscountEditorToggled.subscribe(toggleSpy);

    fixture.componentInstance.onDiscountTypeChanged(1);
    fixture.componentInstance.onDiscountValueChanged(5);
    fixture.componentInstance.toggleEditor();

    expect(typeSpy).toHaveBeenCalledWith(1);
    expect(valueSpy).toHaveBeenCalledWith(5);
    expect(toggleSpy).toHaveBeenCalled();
  });

  it('places record sale after total due and emits submit requests', () => {
    const submitSpy = vi.fn();

    TestBed.configureTestingModule({
      imports: [
        CartCheckoutSummaryComponent,
        TranslocoTestingModule.forRoot({ langs: { en: {} }, preloadLangs: true }),
      ],
    });

    const fixture = TestBed.createComponent(CartCheckoutSummaryComponent);
    fixture.componentInstance.cartLength = 1;
    fixture.componentInstance.submitRequested.subscribe(submitSpy);
    fixture.detectChanges();

    const text = fixture.nativeElement.textContent as string;
    expect(text.indexOf('sales.newSale.totalDue')).toBeLessThan(
      text.indexOf('sales.newSale.recordSale'),
    );

    const buttons = fixture.nativeElement.querySelectorAll('button');
    const button = buttons[buttons.length - 1] as HTMLButtonElement;
    button.click();

    expect(submitSpy).toHaveBeenCalledOnce();
  });

  it('keeps explicit invalid submit reachable so the page can focus its validation summary', () => {
    TestBed.configureTestingModule({
      imports: [
        CartCheckoutSummaryComponent,
        TranslocoTestingModule.forRoot({ langs: { en: {} }, preloadLangs: true }),
      ],
    });

    const fixture = TestBed.createComponent(CartCheckoutSummaryComponent);
    fixture.componentInstance.cartLength = 1;
    fixture.componentInstance.customerForm = new FormControl('', Validators.required);
    fixture.detectChanges();

    const buttons = fixture.nativeElement.querySelectorAll('button');
    expect((buttons[buttons.length - 1] as HTMLButtonElement).disabled).toBe(false);
  });

  it('announces settled totals without changing its live region during preview recalculation', () => {
    TestBed.configureTestingModule({
      imports: [
        CartCheckoutSummaryComponent,
        TranslocoTestingModule.forRoot({ langs: { en: {} }, preloadLangs: true }),
      ],
    });
    const fixture = TestBed.createComponent(CartCheckoutSummaryComponent);
    fixture.componentRef.setInput('cartLength', 1);
    fixture.componentRef.setInput('totalAmount', 120);
    fixture.detectChanges();
    const status = fixture.nativeElement.querySelector('[role="status"]') as HTMLElement;
    expect(status?.textContent).toContain('120.00');
    fixture.componentRef.setInput('loading', true);
    fixture.componentRef.setInput('totalAmount', 135);
    fixture.detectChanges();
    expect(status.textContent).toContain('120.00');
    fixture.componentRef.setInput('loading', false);
    fixture.detectChanges();
    expect(status.textContent).toContain('135.00');
  });

  it('shows configured sale discount in the sale discount editor when active', async () => {
    TestBed.configureTestingModule({
      providers: [{ provide: LocalizationService, useValue: { currentLanguage: () => 'en-IN' } }],
      imports: [
        CartCheckoutSummaryComponent,
        TranslocoTestingModule.forRoot({
          langs: {
            en: {
              sales: {
                newSale: {
                  discounts: {
                    none: 'No discount',
                    percent: 'Percent',
                    flat: 'Flat',
                    configuredSalePercent: 'Configured sale: {{percent}}%',
                  },
                },
              },
            },
          },
          translocoConfig: { availableLangs: ['en'], defaultLang: 'en' },
          preloadLangs: true,
        }),
      ],
    });

    const fixture = TestBed.createComponent(CartCheckoutSummaryComponent);
    fixture.componentInstance.isDiscountEditorOpen = true;
    fixture.componentInstance.saleDiscountType = 0;
    fixture.componentInstance.saleDiscountValue = 0;
    fixture.componentInstance.instantDiscountTypeOptions = [
      { value: 0, labelKey: 'sales.newSale.discounts.none' },
      { value: 1, labelKey: 'sales.newSale.discounts.percent' },
      { value: 2, labelKey: 'sales.newSale.discounts.flat' },
    ];
    fixture.componentInstance.preview = {
      totalAmount: 90,
      totalTaxableAmount: 90,
      totalTaxAmount: 0,
      totalDiscountAmount: 10,
      saleLevelEligibleSubtotal: 100,
      configuredSaleRule: {
        ruleId: 'sale-rule-1',
        ruleType: 'SalePercentage',
        percentage: 10,
        thresholdAmount: null,
      },
      lines: [],
      infos: [],
      warnings: [],
    };

    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    const select = fixture.nativeElement.querySelector('select') as HTMLSelectElement;
    const input = fixture.nativeElement.querySelector('input[type="number"]') as HTMLInputElement;
    const suffix = fixture.nativeElement.querySelector('.discount-value-suffix') as HTMLElement;

    expect(select.options[0].textContent?.trim()).toBe('Configured sale: 10%');
    expect(input.value).toBe('10');
    expect(input.disabled).toBe(true);
    expect(suffix?.textContent?.trim()).toBe('%');
  });

  it('shows pre-discount subtotal, discount before tax, taxable value, tax, and total in additive order', () => {
    TestBed.configureTestingModule({
      providers: [{ provide: LocalizationService, useValue: { currentLanguage: () => 'en-IN' } }],
      imports: [
        CartCheckoutSummaryComponent,
        TranslocoTestingModule.forRoot({
          langs: {
            en: {
              sales: {
                invoice: { taxableValue: 'Taxable value', discount: 'Discount' },
                newSale: {
                  subtotal: 'Subtotal',
                  tax: 'Tax',
                  totalDue: 'Total Due',
                  discounts: { beforeTax: 'Discount before tax' },
                },
              },
            },
          },
          translocoConfig: { availableLangs: ['en'], defaultLang: 'en' },
          preloadLangs: true,
        }),
      ],
    });

    const fixture = TestBed.createComponent(CartCheckoutSummaryComponent);
    const readRows = () =>
      [
        ...(fixture.nativeElement as HTMLElement).querySelectorAll<HTMLElement>(
          '.summary-line, .summary-total',
        ),
      ].map((row) => [...row.children].map((cell) => (cell.textContent ?? '').trim()));

    fixture.componentInstance.preview = {
      totalAmount: 733.32,
      totalTaxableAmount: 698.4,
      totalTaxAmount: 34.92,
      totalDiscountAmount: 77.6,
      saleLevelEligibleSubtotal: 698.4,
      configuredSaleRule: null,
      lines: [],
      infos: [],
      warnings: [],
    };
    fixture.componentInstance.totalAmount = 733.32;
    fixture.componentInstance.totalTaxAmount = 34.92;
    fixture.componentInstance.totalDiscountAmount = 77.6;
    fixture.detectChanges();

    expect(readRows()).toEqual([
      ['Subtotal', '₹776.00'],
      ['Discount before tax', '-₹77.60'],
      ['Taxable value', '₹698.40'],
      ['Tax', '₹34.92'],
      ['Total Due', '₹733.32'],
    ]);

    fixture.componentRef.setInput('noGstOnline', true);
    fixture.componentRef.setInput('preview', {
      ...fixture.componentInstance.preview,
      totalAmount: 698.4,
      totalTaxAmount: 0,
    });
    fixture.componentRef.setInput('totalAmount', 698.4);
    fixture.componentRef.setInput('totalTaxAmount', 0);
    fixture.detectChanges();

    expect(readRows()).toEqual([
      ['Subtotal', '₹776.00'],
      ['Discount', '-₹77.60'],
      ['Total Due', '₹698.40'],
    ]);
  });

  it('shows item discount and sale discount separately on their applicable base amounts', () => {
    TestBed.configureTestingModule({
      providers: [{ provide: LocalizationService, useValue: { currentLanguage: () => 'en-IN' } }],
      imports: [
        CartCheckoutSummaryComponent,
        TranslocoTestingModule.forRoot({
          langs: {
            en: {
              sales: {
                invoice: { taxableValue: 'Taxable Value' },
                newSale: {
                  subtotal: 'Subtotal',
                  tax: 'Tax',
                  totalDue: 'Total Due',
                  discounts: {
                    itemDiscount: 'Item discount',
                    itemDiscountOn: 'Item discount (on {{amount}})',
                    saleDiscount: 'Sale discount',
                    saleDiscountOn: 'Sale discount (on {{amount}})',
                  },
                },
              },
            },
          },
          translocoConfig: { availableLangs: ['en'], defaultLang: 'en' },
          preloadLangs: true,
        }),
      ],
    });

    const fixture = TestBed.createComponent(CartCheckoutSummaryComponent);
    fixture.componentInstance.preview = {
      totalAmount: 2121.65,
      totalTaxableAmount: 2088.48,
      totalTaxAmount: 33.17,
      totalDiscountAmount: 187.52,
      saleLevelEligibleSubtotal: 2198.4,
      configuredSaleRule: {
        ruleId: 'sale-rule-1',
        ruleType: 'SalePercentage',
        percentage: 5,
        thresholdAmount: null,
      },
      lines: [
        {
          preTaxAmountBeforeDiscount: 776,
          itemDiscountAmount: 77.6,
          saleDiscountAmount: 34.92,
        } as SalePreviewDto['lines'][number],
        {
          preTaxAmountBeforeDiscount: 1500,
          itemDiscountAmount: 0,
          saleDiscountAmount: 75,
        } as SalePreviewDto['lines'][number],
      ],
      infos: [],
      warnings: [],
    };
    fixture.componentInstance.totalAmount = 2121.65;
    fixture.componentInstance.totalTaxAmount = 33.17;
    fixture.componentInstance.totalDiscountAmount = 187.52;
    fixture.detectChanges();

    const rows = [
      ...(fixture.nativeElement as HTMLElement).querySelectorAll<HTMLElement>(
        '.summary-line, .summary-total',
      ),
    ].map((row) => [...row.children].map((cell) => (cell.textContent ?? '').trim()));

    expect(rows).toEqual([
      ['Subtotal', '₹2,276.00'],
      ['Item discount (on ₹776.00)', '-₹77.60'],
      ['Sale discount (on ₹2,198.40)', '-₹109.92'],
      ['Taxable Value', '₹2,088.48'],
      ['Tax', '₹33.17'],
      ['Total Due', '₹2,121.65'],
    ]);
  });

  it('disables sale discount options whose limits are zero and keeps select synced', async () => {
    TestBed.configureTestingModule({
      providers: [{ provide: LocalizationService, useValue: { currentLanguage: () => 'en-IN' } }],
      imports: [
        CartCheckoutSummaryComponent,
        TranslocoTestingModule.forRoot({ langs: { en: {} }, preloadLangs: true }),
      ],
    });
    const fixture = TestBed.createComponent(CartCheckoutSummaryComponent);
    const typeSpy = vi.fn();
    Object.assign(fixture.componentInstance, {
      isDiscountEditorOpen: true,
      saleDiscountType: 0 as const,
      isSaleDiscountEligible: true,
      saleDiscountLimits: { isEligible: true, maxPercent: 0, maxFlat: 0.5 },
      instantDiscountTypeOptions: [
        { value: 0 as const, labelKey: 'sales.newSale.discounts.none' },
        { value: 1 as const, labelKey: 'sales.newSale.discounts.percent' },
        { value: 2 as const, labelKey: 'sales.newSale.discounts.flat' },
      ],
      preview: {
        totalAmount: 100,
        totalTaxableAmount: 100,
        totalTaxAmount: 0,
        totalDiscountAmount: 0,
        saleLevelEligibleSubtotal: 100,
        configuredSaleRule: null,
        lines: [],
        infos: [],
        warnings: [],
      },
    });
    fixture.componentInstance.saleDiscountTypeChanged.subscribe(typeSpy);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    const select = fixture.nativeElement.querySelector('select') as HTMLSelectElement;
    expect([select.options[0].disabled, select.options[1].disabled, select.options[2].disabled]).toEqual([false, true, false]);

    const setValue = vi.fn();
    fixture.componentInstance.onDiscountTypeChanged(1, { control: { setValue } } as never);

    expect(typeSpy).not.toHaveBeenCalled();
    expect(setValue).toHaveBeenCalledWith(0, { emitEvent: false });
  });
});
