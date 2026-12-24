export function parseLocalBoundaryDate(value: string, endOfDay: boolean): Date | null {
  const match = /^(\d{4})-(\d{2})-(\d{2})$/.exec(value?.trim() ?? '');
  if (!match) {
    return null;
  }
  const year = Number(match[1]);
  const month = Number(match[2]) - 1;
  const day = Number(match[3]);
  return endOfDay
    ? new Date(year, month, day, 23, 59, 59, 999)
    : new Date(year, month, day, 0, 0, 0, 0);
}

const PROFIT_LOSS_MAX_DAYS = 90;

/** Counts both end dates, like the server. Takes ISO dates (yyyy-MM-dd). */
export function isProfitLossRangeTooLong(from: string, to: string): boolean {
  const days = (Date.parse(`${to}T00:00:00Z`) - Date.parse(`${from}T00:00:00Z`)) / 86_400_000;
  return days >= PROFIT_LOSS_MAX_DAYS;
}

export function getRelativeStartDate(daysBack: number): Date {
  const date = new Date();
  date.setDate(date.getDate() - daysBack);
  date.setHours(0, 0, 0, 0);
  return date;
}

export function getEndOfToday(): Date {
  const date = new Date();
  date.setHours(23, 59, 59, 999);
  return date;
}

export function buildPaginationItems(
  totalPages: number,
  currentPage: number,
): ReadonlyArray<number | 'ellipsis'> {
  if (totalPages <= 7) {
    return Array.from({ length: totalPages }, (_, index) => index + 1);
  }
  const items: Array<number | 'ellipsis'> = [];
  const pushUnique = (value: number | 'ellipsis') => {
    if (items.length === 0 || items[items.length - 1] !== value) {
      items.push(value);
    }
  };
  pushUnique(1);
  const start = Math.max(2, currentPage - 1);
  const end = Math.min(totalPages - 1, currentPage + 1);
  if (start > 2) {
    pushUnique('ellipsis');
  }
  for (let p = start; p <= end; p += 1) {
    pushUnique(p);
  }
  if (end < totalPages - 1) {
    pushUnique('ellipsis');
  }
  pushUnique(totalPages);
  return items;
}
