import { AccountAccess } from './core/auth/account-access';
import { AuthService } from './core/auth/auth.service';
import { ChangeDetectionStrategy, Component, Injector, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterOutlet } from '@angular/router';
import { TranslocoPipe } from '@jsverse/transloco';
import { filter, firstValueFrom, map } from 'rxjs';
import { ShopContextService } from './core/context/shop-context.service';
import { ShopDataAccessService } from './core/context/shop-data-access.service';
import { ProductCatalogSyncService } from './core/services/product-catalog-sync.service';

@Component({
  selector: 'app-root',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterOutlet, RouterLink, TranslocoPipe],
  templateUrl: './app.html',
  styleUrl: './app.scss'
})
export class App {
  readonly access = inject(AccountAccess);
  readonly retrying = signal(false);
  private readonly injector = inject(Injector);

  async retry(): Promise<void> {
    this.retrying.set(true);
    try {
      const auth = this.injector.get(AuthService);
      const session = await firstValueFrom(auth.refreshAccessToken({ preserveSessionOnError: true }));
      if (session) {
        this.access.paused.set(false);
        if (this.router.url === '/login') await this.router.navigateByUrl('/');
      }
    } catch {
      // Remain paused. Do not replay a write or discard any draft.
    } finally {
      this.retrying.set(false);
    }
  }

  private readonly _accessObservation = inject(ShopDataAccessService);
  private readonly context = inject(ShopContextService);
  private readonly router = inject(Router);
  private readonly standaloneDataRoute = toSignal(this.router.events.pipe(
    filter((event): event is NavigationEnd => event instanceof NavigationEnd),
    map(() => this.router.routerState.snapshot.root.firstChild?.data['standaloneShopData'] === true),
  ), { initialValue: false });

  readonly hideStandaloneShopData = computed(() =>
    this.standaloneDataRoute() && (this.context.dataRestricted() || this.context.transitioning()));

  private readonly _catalogSync = inject(ProductCatalogSyncService);
}
