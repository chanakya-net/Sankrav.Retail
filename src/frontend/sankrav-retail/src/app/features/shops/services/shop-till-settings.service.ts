import { Injectable, inject } from '@angular/core';
import { tap } from 'rxjs';

import { API_BASE_URL } from '../../../core/auth/auth.constants';
import { TillSettingsEvents } from '../../tills/services/till-settings-events.service';
import { ShopScopedSettingsBase } from './shop-scoped-settings.base';

export interface ShopTillSettings {
  shopId: string;
  available: boolean;
  enabled: boolean;
  version: number;
  openSessionCount: number;
  awaitingReviewCount: number;
  pendingOfflineCount: number;
}

export interface UpdateShopTillSettings {
  enabled: boolean;
  expectedVersion: number;
  reason: string;
  confirmed: boolean;
}

@Injectable({ providedIn: 'root' })
export class ShopTillSettingsService extends ShopScopedSettingsBase {
  private readonly events = inject(TillSettingsEvents);
  private readonly versions = new Map<string, number>();

  read(shopId: string) {
    return this.scopedGet<ShopTillSettings>(shopId, this.url(shopId)).pipe(
      tap((state) => {
        const previous = this.versions.get(shopId);
        this.versions.set(shopId, state.version);
        if (previous !== undefined && previous !== state.version) {
          this.events.publish(shopId);
        }
      }),
    );
  }

  update(shopId: string, request: UpdateShopTillSettings) {
    return this.ownerPut<ShopTillSettings, UpdateShopTillSettings>(
      shopId,
      this.url(shopId),
      request,
    ).pipe(
      tap((state) => {
        this.versions.set(shopId, state.version);
        this.events.publish(shopId);
      }),
    );
  }

  private url(shopId: string): string {
    return `${API_BASE_URL}/shops/${encodeURIComponent(shopId)}/till-settings`;
  }
}
