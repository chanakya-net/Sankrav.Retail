import { TestBed } from '@angular/core/testing';
import { afterEach, describe, expect, it } from 'vitest';

import { NewSalePageComponent } from '../../../app/features/sales/pages/new-sale-page.component';
import { setupNewSalePageTestBed } from './test-helpers';

function setup(offline = false) {
  const { deps } = setupNewSalePageTestBed();
  deps.networkStatus.canReachApi.set(!offline);
  const fixture = TestBed.createComponent(NewSalePageComponent);
  fixture.detectChanges();
  const vm = fixture.componentInstance.vm;
  vm.onCustomerSectionSelected({ customerId: 'cust-1', name: 'Alice', phoneNumber: '+919999111222', address: null });
  fixture.detectChanges();
  vm.checkoutPreview.set({
    totalAmount: 100,
    totalTaxableAmount: 100,
    totalTaxAmount: 0,
    totalDiscountAmount: 0,
    saleLevelEligibleSubtotal: 100,
    configuredSaleRule: null,
    lines: [],
    infos: [],
    warnings: [],
  });
  fixture.detectChanges();
  const root = fixture.nativeElement as HTMLElement;
  const active = () => {
    fixture.detectChanges();
    const pills = [...root.querySelectorAll('.payment-mode-pill')];
    return pills.flatMap((pill, index) =>
      pill.getAttribute('aria-pressed') === 'true' ? [vm.paymentMethodsForSelection()[index].label] : [],
    );
  };
  return { vm, active };
}

describe('automatic customer credit', () => {
  afterEach(() => {
    TestBed.resetTestingModule();
  });

  it.each([false, true])('posts only the collected method unless the whole amount is due (offline %s)', (offline) => {
    const { vm, active } = setup(offline);
    expect(active()).toEqual(['Cash']);
    vm.onPaymentPaidAmountChanged(50);
    expect(active()).toEqual(['Cash', 'Credit']);
    expect(vm.checkoutPaymentMethod()).toBe(1);
    vm.onPaymentMethodChanged('UPI');
    expect(active()).toEqual(['UPI', 'Credit']);
    expect(vm.checkoutPaymentMethod()).toBe(2);
    expect(vm.dueAmountValue()).toBe(50);
    vm.onPaymentPaidAmountChanged(0);
    expect(active()).toEqual(['Credit']);
    expect(vm.checkoutPaymentMethod()).toBe(4);
    expect(vm.dueAmountValue()).toBe(100);
    vm.onPaymentDueAmountChanged(20);
    expect(active()).toEqual(['UPI', 'Credit']);
    expect(vm.paidAmountValue()).toBe(80);
    vm.onPaymentDueAmountChanged(0);
    expect(active()).toEqual(['UPI']);
    expect(vm.paidAmountValue()).toBe(100);
  });

  it('lets the cashier switch to full credit and back, then clears dues for a walk-in', () => {
    const { vm, active } = setup();
    vm.onPaymentMethodChanged('Credit');
    expect(active()).toEqual(['Credit']);
    expect(vm.paidAmountValue()).toBe(0);
    vm.onPaymentMethodChanged('Card');
    expect(active()).toEqual(['Card']);
    expect(vm.paidAmountValue()).toBe(100);
    vm.onPaymentDueAmountChanged(0.01);
    expect(active()).toEqual(['Card', 'Credit']);
    vm.onCustomerSectionSelected(null);
    expect(active()).toEqual(['Card']);
    expect(vm.dueAmountValue()).toBe(0);
    expect(vm.paymentMethodsForSelection()).toHaveLength(3);
  });

  it('applies automatic credit only to the amount left after store vouchers', () => {
    const { vm, active } = setup();
    vm.verifiedCreditNote.set({
      creditNoteId: 'cn-1', code: 'CN-1', availableBalance: 60, status: 'Active', expiresAt: null,
      customerName: 'Alice', originalAmount: 60,
    });
    vm.onApplyVerifiedCreditNote();
    vm.onPaymentMethodChanged('Credit');
    expect(active()).toEqual(['Credit']);
    expect(vm.dueAmountValue()).toBe(40);
    vm.onPaymentPaidAmountChanged(40);
    expect(active()).toEqual(['Cash']);
    expect(vm.dueAmountValue()).toBe(0);
  });
});
