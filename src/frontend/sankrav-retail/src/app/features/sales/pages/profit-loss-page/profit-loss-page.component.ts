import { CommonModule } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  computed,
  effect,
  inject,
  linkedSignal,
  signal,
} from '@angular/core';
import { takeUntilDestroyed, toObservable, toSignal } from '@angular/core/rxjs-interop';
import { Subject, debounceTime, distinctUntilChanged, map, merge } from 'rxjs';
import { FormsModule } from '@angular/forms';
import {
  IbButtonDirective,
  IbKbdComponent,
  IbShortcutRegistryService,
  IbTagComponent,
  type IbTagTone,
} from '@sankrav.retail/ui';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';
import {
  LucideChevronLeft,
  LucideChevronRight,
  LucideInfo,
  LucideRefreshCw,
  LucideSearch,
  LucideTrendingUp,
  LucideUpload,
  LucideX,
} from '@lucide/angular';

import { ApiErrorMessageService } from '../../../../core/i18n/api-error-message.service';
import { LocaleFormattingService } from '../../../../core/i18n/locale-formatting.service';
import { LocalizationService } from '../../../../core/i18n/localization.service';
import { createExportOperationKey } from '../../../../core/notifications/export-job-retry.util';
import { ExportJobsNotificationSource } from '../../../../core/notifications/export-jobs-notification.source';
import { PageSkeletonComponent } from '../../../../shared/components/page-skeleton/page-skeleton.component';
import { formatLocalIsoDate } from '../../../../shared/utils/date-time.util';
import {
  buildPaginationItems,
  getEndOfToday,
  getRelativeStartDate,
  isProfitLossRangeTooLong,
  parseLocalBoundaryDate,
} from '../../utils/sales-report-date.util';
import type {
  ProfitLossReportItemDto,
  ProfitLossReportQueryParams,
  ProfitLossReportRowType,
  ProfitLossReportTypeFilter,
} from '../../services/sale.models';
import { SalesFacade } from '../../state/sales.facade';

@Component({
  selector: 'app-profit-loss-page',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    CommonModule,
    FormsModule,
    IbButtonDirective,
    IbKbdComponent,
    IbTagComponent,
    LucideChevronLeft,
    LucideChevronRight,
    LucideInfo,
    LucideRefreshCw,
    LucideSearch,
    LucideTrendingUp,
    LucideUpload,
    LucideX,
    PageSkeletonComponent,
    TranslocoPipe,
  ],
  templateUrl: './profit-loss-page.component.html',
  styleUrl: './profit-loss-page.component.scss',
})
export class ProfitLossPageComponent {
  private readonly transloco = inject(TranslocoService);
  private readonly localeFormatting = inject(LocaleFormattingService);
  private readonly localization = inject(LocalizationService);
  private readonly salesFacade = inject(SalesFacade);
  private readonly exportJobs = inject(ExportJobsNotificationSource);
  private readonly apiErrors = inject(ApiErrorMessageService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly element = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly shortcuts = inject(IbShortcutRegistryService, { optional: true });
  private readonly searchReset = new Subject<string>();

  readonly report = this.salesFacade.profitLossItems;
  readonly summary = this.salesFacade.profitLossSummary;
  readonly pagination = this.salesFacade.profitLossPagination;
  readonly tableData = computed(() => [...this.report()]);
  readonly searchValue = signal('');
  readonly fromDate = signal<Date>(this.getDefaultFromDate());
  readonly toDate = signal<Date>(this.getDefaultToDate());
  readonly fromDateValue = computed(() => formatLocalIsoDate(this.fromDate()));
  readonly toDateValue = computed(() => formatLocalIsoDate(this.toDate()));
  readonly rangeTooLong = computed(() =>
    isProfitLossRangeTooLong(this.fromDateValue(), this.toDateValue()),
  );
  readonly typeFilter = signal<ProfitLossReportTypeFilter>('all');
  readonly debouncedSearch = toSignal(
    merge(
      toObservable(this.searchValue).pipe(
        map((value) => value.trim()),
        debounceTime(300),
      ),
      this.searchReset,
    ).pipe(distinctUntilChanged()),
    { initialValue: '' },
  );
  readonly pageSize = linkedSignal(() => this.getDefaultPageSize(this.pagination().pageSize));
  readonly pageNumber = linkedSignal({
    source: () => this.getFilterKey(),
    computation: () => 1,
  });
  readonly isLoading = this.salesFacade.loadingProfitLossReport;
  readonly isExporting = signal(false);
  readonly serverError = this.salesFacade.errorMessage;
  readonly exportError = signal('');
  readonly showEconomicsNotes = signal(false);
  readonly loadingRows = [1, 2, 3, 4, 5];

  toggleEconomicsNotes(): void {
    this.showEconomicsNotes.update((open) => !open);
  }

  readonly typeFilterOptions = [
    { label: 'sales.profitLoss.filters.type.all', value: 'all' as const },
    { label: 'sales.profitLoss.filters.type.sale', value: 'sale' as const },
    { label: 'sales.profitLoss.filters.type.saleReturn', value: 'saleReturn' as const },
    {
      label: 'sales.profitLoss.filters.type.saleCancellation',
      value: 'saleCancellation' as const,
    },
    {
      label: 'sales.profitLoss.filters.type.inventoryAdjustment',
      value: 'inventoryAdjustment' as const,
    },
  ];

  readonly pageSizeOptions = [
    { label: '10', value: 10 },
    { label: '20', value: 20 },
    { label: '50', value: 50 },
  ];

  readonly economics = computed(() =>
    this.rangeTooLong() ? null : (this.summary()?.economics ?? null),
  );
  readonly kpiCards = [
    {
      label: 'sales.profitLoss.economics.netSales',
      value: () => this.economics()?.netSalesExcludingTax ?? null,
      currency: true,
      tone: 'amber',
    },
    {
      label: 'sales.profitLoss.economics.cogs',
      value: () => this.economics()?.cogs ?? null,
      currency: true,
      tone: 'terracotta',
    },
    {
      label: 'sales.profitLoss.economics.stockLoss',
      value: () => this.economics()?.stockLoss ?? null,
      currency: true,
      tone: 'terracotta',
    },
    {
      label: 'sales.profitLoss.economics.trading',
      value: () => this.economics()?.grossTradingProfit ?? null,
      currency: true,
      tone: 'sage',
    },
    {
      label: 'sales.profitLoss.economics.opex',
      value: () => this.economics()?.operatingExpenses ?? null,
      currency: true,
      tone: 'amber',
    },
    {
      label: 'sales.profitLoss.economics.operating',
      value: () => this.economics()?.operatingProfit ?? null,
      currency: true,
      tone: 'sage',
    },
    {
      label: 'sales.profitLoss.economics.margin',
      value: () => this.economics()?.grossMarginPercent ?? null,
      percent: true,
      tone: 'ink',
    },
    {
      label: 'sales.profitLoss.economics.markup',
      value: () => this.economics()?.markupPercent ?? null,
      percent: true,
      tone: 'ink',
    },
  ];

  readonly totalPages = computed(() =>
    Math.max(1, Math.ceil(this.pagination().totalCount / Math.max(1, this.pageSize()))),
  );

  readonly rangeStart = computed(() => {
    const { totalCount, pageNumber, pageSize } = this.pagination();
    return totalCount === 0 ? 0 : (pageNumber - 1) * pageSize + 1;
  });

  readonly rangeEnd = computed(() => {
    const { totalCount, pageNumber, pageSize } = this.pagination();
    return totalCount === 0 ? 0 : Math.min(totalCount, pageNumber * pageSize);
  });

  readonly paginationItems = computed(() => this.getPaginationItems(this.totalPages(), this.pageNumber()));

  constructor() {
    this.registerScreenShortcuts();
    this.setupEffects();
  }

  totalAmount(value: number | null | undefined): string {
    if (value == null) {
      return this.transloco.translate('sales.profitLoss.economics.notAvailable');
    }
    return this.localeFormatting.formatMoney(value);
  }

  formatMarginPercent(value: number | null | undefined): string {
    if (value == null) {
      return this.transloco.translate('sales.profitLoss.economics.notAvailable');
    }
    const formatted = new Intl.NumberFormat(this.localization.currentLanguage(), {
      minimumFractionDigits: 1,
      maximumFractionDigits: 1,
    }).format(value);
    return `${formatted}%`;
  }

  getKpiValue(kpi: { value: () => number | null; currency?: boolean; percent?: boolean }): string {
    const value = kpi.value();
    if (value == null) {
      return this.transloco.translate('sales.profitLoss.economics.notAvailable');
    }
    return kpi.percent ? this.formatMarginPercent(value) : this.totalAmount(value);
  }

  getProfitSeverity(amount: number): 'success' | 'danger' {
    return amount >= 0 ? 'success' : 'danger';
  }

  getTypeBadgeSeverity(
    rowType: ProfitLossReportItemDto['rowType'],
  ): 'success' | 'info' | 'warn' | 'danger' | 'secondary' {
    switch (rowType) {
      case 'Sale':
        return 'success';
      case 'SaleReturn':
        return 'warn';
      case 'InventoryAdjustment':
        return 'secondary';
      default:
        return 'info';
    }
  }

  getTypeBadgeTone(rowType: ProfitLossReportItemDto['rowType']): IbTagTone {
    const sev = this.getTypeBadgeSeverity(rowType);
    return sev === 'secondary' ? 'neutral' : sev;
  }

  getRowTypeTranslationKey(rowType: ProfitLossReportRowType): string {
    return `sales.profitLoss.rowTypes.${rowType}`;
  }

  getPartyFallbackTranslationKey(item: ProfitLossReportItemDto): string {
    return item.rowType === 'InventoryAdjustment'
      ? 'sales.profitLoss.adjustmentParty'
      : 'sales.history.walkIn';
  }

  onFromDateChange(value: string): void {
    const parsed = this.parseLocalDate(value, false);
    if (parsed) {
      this.fromDate.set(parsed);
    }
  }

  onToDateChange(value: string): void {
    const parsed = this.parseLocalDate(value, true);
    if (parsed) {
      this.toDate.set(parsed);
    }
  }

  refreshReport(): void {
    if (!this.rangeTooLong()) {
      this.salesFacade.loadProfitLossReport(this.buildQueryParams());
    }
  }

  onPageChange(nextPage: number): void {
    this.pageNumber.set(Math.min(Math.max(1, nextPage), this.totalPages()));
  }

  onPageSizeChange(nextPageSize: number): void {
    this.pageSize.set(this.getDefaultPageSize(nextPageSize));
  }

  clearFilters(): void {
    this.fromDate.set(this.getDefaultFromDate());
    this.toDate.set(this.getDefaultToDate());
    this.typeFilter.set('all');
    this.searchValue.set('');
    this.searchReset.next('');
    this.pageSize.set(20);
    this.pageNumber.set(1);
  }

  onExport(): void {
    if (this.isExporting() || this.rangeTooLong()) {
      return;
    }

    this.exportError.set('');
    const params = this.buildExportParams();
    this.isExporting.set(true);

    this.exportJobs
      .enqueue({
        operationKey: createExportOperationKey(),
        kind: 'ProfitLoss',
        parameters: params,
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.isExporting.set(false);
        },
        error: (error: unknown) => {
          this.isExporting.set(false);
          const { messageKey } = this.apiErrors.resolve(error, {
            fallbackKey: 'sales.profitLoss.errors.exportFailed',
          });
          this.exportError.set(messageKey);
        },
      });
  }

  private registerScreenShortcuts(): void {
    if (!this.shortcuts) {
      return;
    }
    const group = this.transloco.translate('shell.shortcutGroups.screen');
    this.shortcuts.registerMany(
      [
        {
          id: 'profit-loss-focus-search',
          keys: '/',
          displayKeys: ['/'],
          label: this.transloco.translate('sales.profitLoss.controls.searchPlaceholder'),
          group,
          run: () => {
            const input = this.element.nativeElement.querySelector<HTMLInputElement>('.search-field input');
            input?.focus();
            input?.select();
          },
        },
        {
          id: 'profit-loss-refresh',
          keys: 'R',
          displayKeys: ['R'],
          label: this.transloco.translate('sales.offlineReconciliation.refresh'),
          group,
          run: () => this.refreshReport(),
        },
      ],
      this.destroyRef,
    );
  }

  private setupEffects(): void {
    effect(() => this.refreshReport());
  }

  private buildQueryParams(): ProfitLossReportQueryParams {
    const type = this.typeFilter();
    return {
      from: formatLocalIsoDate(this.fromDate()),
      to: formatLocalIsoDate(this.toDate()),
      type: type === 'all' ? undefined : type,
      search: this.debouncedSearch() || undefined,
      page: this.pageNumber(),
      pageSize: this.pageSize(),
    };
  }

  private buildExportParams() {
    const type = this.typeFilter();
    return {
      from: formatLocalIsoDate(this.fromDate()),
      to: formatLocalIsoDate(this.toDate()),
      type: type === 'all' ? undefined : type,
      search: this.debouncedSearch() || undefined,
      format: 'xlsx' as const,
    };
  }

  private getFilterKey(): string {
    return [
      formatLocalIsoDate(this.fromDate()),
      formatLocalIsoDate(this.toDate()),
      this.typeFilter(),
      this.debouncedSearch(),
      this.pageSize(),
    ].join('|');
  }

  private parseLocalDate(value: string, endOfDay: boolean): Date | null {
    return parseLocalBoundaryDate(value, endOfDay);
  }

  private getDefaultFromDate(): Date {
    return getRelativeStartDate(6);
  }

  private getDefaultToDate(): Date {
    return getEndOfToday();
  }

  private getDefaultPageSize(value: number): number {
    return Math.max(1, value || 20);
  }

  private getPaginationItems(totalPages: number, currentPage: number): ReadonlyArray<number | 'ellipsis'> {
    return buildPaginationItems(totalPages, currentPage);
  }
}
