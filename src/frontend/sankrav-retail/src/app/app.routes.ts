import type { Routes } from '@angular/router';

import { authGuard } from './core/guards/auth.guard';
import { offlineInvoicePrintGuard } from './core/guards/offline-invoice-print.guard';

export const routes: Routes = [
  {
    path: 'shops/setup/sample',
    data: { standaloneShopData: true },
    canActivate: [authGuard],
    loadComponent: () =>
      import('./features/shops/pages/shop-setup-sample-page.component').then(
        (m) => m.ShopSetupSamplePageComponent,
      ),
  },
  {
    path: 'tills/sessions/:id/print',
    data: { standaloneShopData: true },
    canActivate: [authGuard],
    loadComponent: () =>
      import('./features/tills/pages/till-close-print-page.component').then(
        (m) => m.TillClosePrintPageComponent,
      ),
  },
  ...['login', 'join', 'app-sign-in', 'app-return/:channel', 'auth/logout-callback', 'account-deletion'].map((path) => ({
    path,
    loadComponent: () =>
      import('./features/auth/pages/login-page.component').then((m) => m.LoginPageComponent),
  })),
  {
    path: 'sales/:saleId/print',
    data: { standaloneShopData: true },
    canActivate: [offlineInvoicePrintGuard],
    loadComponent: () =>
      import('./features/sales/pages/sale-invoice-print-page/sale-invoice-print-page.component').then(
        (m) => m.SaleInvoicePrintPageComponent,
      ),
  },
  {
    path: 'sales/returns/:saleReturnId/credit-note/print',
    data: { standaloneShopData: true },
    canActivate: [authGuard],
    loadComponent: () =>
      import(
        './features/sales/pages/credit-note-document-print-page/credit-note-document-print-page.component'
      ).then((m) => m.CreditNoteDocumentPrintPageComponent),
  },
  {
    path: 'sales/credit-notes/:code/print',
    data: { standaloneShopData: true },
    canActivate: [authGuard],
    loadComponent: () =>
      import('./features/sales/pages/credit-note-print-page/credit-note-print-page.component').then(
        (m) => m.CreditNotePrintPageComponent,
      ),
  },
  {
    path: 'supplier-returns/:returnId/debit-note/print',
    data: { standaloneShopData: true },
    canActivate: [authGuard],
    loadComponent: () =>
      import('./features/supplier-returns/pages/supplier-return-debit-note-print.component').then(
        (m) => m.SupplierReturnDebitNotePrintComponent,
      ),
  },
  {
    path: 'inventory/purchase-orders/:purchaseOrderId/print',
    data: { standaloneShopData: true },
    canActivate: [authGuard],
    loadComponent: () =>
      import('./features/purchase-orders/components/purchase-order-print-view.component').then(
        (m) => m.PurchaseOrderPrintViewComponent,
      ),
  },
  {
    path: '',
    canActivate: [authGuard],
    data: { allowOfflineSalesGracePaths: ['/sales/new'] },
    loadChildren: () => import('./core/layout/shell.routes').then((m) => m.shellRoutes),
  },
  {
    path: '**',
    loadComponent: () =>
      import('./features/not-found/pages/not-found-page.component').then(
        (m) => m.NotFoundPageComponent,
      ),
  },
];
