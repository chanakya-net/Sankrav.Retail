import { buildPreviewInvoiceDocument } from './shop-invoice-format-preview.util';

describe('shop-invoice-format-preview.util', () => {
  afterEach(() => {
    vi.useRealTimers();
  });

  it('uses the local calendar date for businessDate rather than UTC slice', () => {
    vi.useFakeTimers();
    // 00:30 local time: in UTC+05:30 (IST), UTC is still the previous calendar day.
    const localEarlyMorning = new Date(2026, 6, 15, 0, 30, 0);
    vi.setSystemTime(localEarlyMorning);

    const doc = buildPreviewInvoiceDocument(null, 'Demo Shop', 'Walk-in', ['Item A', 'Item B']);
    expect(doc.businessDate).toBe('2026-07-15');
  });
});
