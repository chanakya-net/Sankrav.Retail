import { Injectable } from '@angular/core';

import { SHOP_ENDPOINTS } from '../../../core/auth/auth.constants';
import { ShopScopedSettingsBase } from './shop-scoped-settings.base';

export interface ShopTallySettings {
  readonly shopId: string;
  readonly companyName: string | null;
  readonly version: number;
}

export interface UpdateShopTallySettingsRequest {
  readonly companyName: string | null;
  readonly expectedVersion: number;
}

@Injectable({ providedIn: 'root' })
export class ShopTallySettingsService extends ShopScopedSettingsBase {
  get(shopId: string) {
    return this.scopedGet<ShopTallySettings>(shopId, SHOP_ENDPOINTS.tallySettings(shopId));
  }

  update(shopId: string, body: UpdateShopTallySettingsRequest) {
    return this.ownerPut<ShopTallySettings, UpdateShopTallySettingsRequest>(
      shopId,
      SHOP_ENDPOINTS.tallySettings(shopId),
      body,
    );
  }
}
