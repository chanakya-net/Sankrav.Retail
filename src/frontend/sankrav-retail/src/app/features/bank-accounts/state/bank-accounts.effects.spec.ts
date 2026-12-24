import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Actions } from '@ngrx/effects';
import type { Action } from '@ngrx/store';
import { Subject } from 'rxjs';
import { describe, expect, it } from 'vitest';

import { ShopPermissionsService } from '../../../core/layout/shop-permissions.service';
import { ShopsActions } from '../../shops/state/shops.actions';
import { BankAccountService } from '../services/bank-account.service';
import { BankAccountsActions } from './bank-accounts.actions';
import { BankAccountsEffects } from './bank-accounts.effects';

function setup(ownerOrManager: boolean) {
  const actions$ = new Subject<Action>();
  TestBed.configureTestingModule({
    providers: [
      BankAccountsEffects,
      { provide: Actions, useValue: actions$ },
      { provide: BankAccountService, useValue: {} },
      { provide: ShopPermissionsService, useValue: { isOwnerOrManagerOfActiveShop: signal(ownerOrManager) } },
    ],
  });
  const reloads: Action[] = [];
  TestBed.inject(BankAccountsEffects).reloadBankAccountsAfterShopSwitch$.subscribe((action) => reloads.push(action));
  return { actions$, reloads };
}

describe('BankAccountsEffects', () => {
  it.each([
    { member: 'an owner or manager', ownerOrManager: true, expected: [BankAccountsActions.loadBankAccountsRequested()] },
    { member: 'staff, whom the API refuses', ownerOrManager: false, expected: [] },
  ])('reloads bank accounts after the default shop changes only for $member', ({ ownerOrManager, expected }) => {
    const { actions$, reloads } = setup(ownerOrManager);

    actions$.next(ShopsActions.setDefaultShopSucceeded());

    expect(reloads).toEqual(expected);
  });
});
