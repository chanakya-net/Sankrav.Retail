import { Injectable } from '@angular/core';

import { SHOP_ENDPOINTS } from '../../../core/auth/auth.constants';
import type {
  DeclareGstFilingProfileRequest,
  GstFilingProfileDto,
} from './shop-gst-filing-profile.models';
import { ShopScopedSettingsBase } from './shop-scoped-settings.base';

@Injectable({ providedIn: 'root' })
export class ShopGstFilingProfileService extends ShopScopedSettingsBase {
  get(shopId: string) {
    return this.scopedGet<GstFilingProfileDto>(shopId, SHOP_ENDPOINTS.gstFilingProfile(shopId));
  }

  declare(shopId: string, body: DeclareGstFilingProfileRequest) {
    return this.ownerPut<GstFilingProfileDto, DeclareGstFilingProfileRequest>(
      shopId,
      SHOP_ENDPOINTS.gstFilingProfile(shopId),
      body,
    );
  }
}
