import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { TranslocoPipe } from '@jsverse/transloco';

import { LocaleBusinessDatePipe } from '../../../shared/pipes/locale-business-date.pipe';
import type {
  InvoiceFormatTemplate,
  InvoiceLogoAlignment,
  InvoiceLogoSize,
} from '../../shops/services/shop-invoice-format.models';
import type { InvoiceDocumentBuyer, InvoiceDocumentSeller } from '../services/sale.models';
import { hasDistinctSellerTradeName } from './sale-invoice-document.util';

/**
 * Presentational seller, document-meta and buyer block shared by GST A4 documents
 * (tax invoices, bills of supply and GST credit notes). Renders only frozen snapshot facts.
 */
@Component({
  selector: 'app-gst-document-parties',
  standalone: true,
  imports: [LocaleBusinessDatePipe, TranslocoPipe],
  templateUrl: './gst-document-parties.component.html',
  styleUrl: './gst-document-parties.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class GstDocumentPartiesComponent {
  readonly seller = input.required<InvoiceDocumentSeller>();
  readonly buyer = input.required<InvoiceDocumentBuyer>();
  readonly titleKey = input.required<string>();
  readonly numberLabelKey = input.required<string>();
  readonly documentNumber = input<string | null>(null);
  readonly dateLabelKey = input.required<string>();
  readonly businessDate = input.required<string>();
  readonly placeOfSupplyStateCode = input.required<string>();
  readonly placeOfSupplyStateName = input.required<string>();
  readonly reverseCharge = input<boolean>(false);
  readonly template = input<InvoiceFormatTemplate>('ClassicA4');
  readonly logoUrl = input<string | null>(null);
  readonly logoSize = input<InvoiceLogoSize>('Medium');
  readonly logoAlignment = input<InvoiceLogoAlignment>('Left');
  readonly shopTagline = input<string | null>(null);
  readonly showBuyerDetails = input<boolean>(true);

  readonly showTradeName = computed(() => hasDistinctSellerTradeName(this.seller()));
  readonly reverseChargeKey = computed(() =>
    this.reverseCharge() ? 'sales.invoice.reverseChargeYes' : 'sales.invoice.reverseChargeNo',
  );
  readonly headerClass = computed(() => {
    const tpl = this.template();
    const align = this.logoAlignment();
    return {
      invoice__header: true,
      'invoice__header--modern': tpl === 'ModernA4',
      'invoice__header--compact': tpl === 'CompactA5',
      'invoice__header--align-center': align === 'Center',
      'invoice__header--align-right': align === 'Right',
    };
  });
  readonly logoClass = computed(() => {
    const size = this.logoSize();
    return {
      'invoice__shop-logo': true,
      'invoice__shop-logo--sm': size === 'Small',
      'invoice__shop-logo--md': size === 'Medium',
      'invoice__shop-logo--lg': size === 'Large',
    };
  });
}
