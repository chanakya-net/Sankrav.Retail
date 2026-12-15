import {
  buildPaginationItems,
  getEndOfToday,
  getRelativeStartDate,
  parseLocalBoundaryDate,
} from './sales-report-date.util';

describe('sales-report-date.util', () => {
  it('parses YYYY-MM-DD local start and end-of-day boundaries and rejects invalid strings', () => {
    const start = parseLocalBoundaryDate('2026-07-15', false);
    const end = parseLocalBoundaryDate('2026-07-15', true);

    expect(start?.getFullYear()).toBe(2026);
    expect(start?.getMonth()).toBe(6);
    expect(start?.getDate()).toBe(15);
    expect(start?.getHours()).toBe(0);
    expect(end?.getHours()).toBe(23);
    expect(end?.getMinutes()).toBe(59);
    expect(end?.getSeconds()).toBe(59);
    expect(parseLocalBoundaryDate('invalid', false)).toBeNull();
  });

  it('computes local relative start date and end of today', () => {
    const start = getRelativeStartDate(7);
    const end = getEndOfToday();

    expect(start.getHours()).toBe(0);
    expect(start.getMinutes()).toBe(0);
    expect(end.getHours()).toBe(23);
    expect(end.getMinutes()).toBe(59);
    expect(end.getTime()).toBeGreaterThan(start.getTime());
  });

  it('builds compact pagination ranges with ellipses for large page counts', () => {
    expect(buildPaginationItems(5, 3)).toEqual([1, 2, 3, 4, 5]);
    expect(buildPaginationItems(12, 1)).toEqual([1, 2, 'ellipsis', 12]);
    expect(buildPaginationItems(12, 6)).toEqual([1, 'ellipsis', 5, 6, 7, 'ellipsis', 12]);
    expect(buildPaginationItems(12, 12)).toEqual([1, 'ellipsis', 11, 12]);
  });
});
