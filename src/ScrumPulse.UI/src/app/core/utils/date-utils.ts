export const DAY_IN_MS = 24 * 60 * 60 * 1000;
export const ONE_WEEK_IN_MS = 7 * DAY_IN_MS;
export const TWO_WEEKS_IN_MS = 14 * DAY_IN_MS;

export interface SelectOption<T = string> {
  value: T;
  label: string;
}

export interface DateRangePreset {
  startDate: string;
  endDate: string;
}

export function generateDynamicMonths(pastCount: number, futureCount: number, includeAllOption = false): SelectOption<string>[] {
  const options: SelectOption<string>[] = [];
  
  if (includeAllOption) {
    options.push({ value: 'ALL', label: 'All Months' });
  }

  const now = new Date();
  const currentYear = now.getFullYear();
  const currentMonth = now.getMonth(); // 0-indexed

  for (let offset = futureCount; offset >= -pastCount; offset--) {
    const date = new Date(currentYear, currentMonth + offset, 1);
    const year = date.getFullYear();
    const month = String(date.getMonth() + 1).padStart(2, '0');
    const value = `${year}-${month}`;
    
    const monthName = date.toLocaleString('default', { month: 'long' });
    const isCurrent = offset === 0;
    const label = `${monthName} ${year}${isCurrent ? ' (Current)' : ''}`;

    options.push({ value, label });
  }

  return options;
}

export function generateCalendarYearMonths(year: number): SelectOption<string>[] {
  const options: SelectOption<string>[] = [];
  const now = new Date();
  const currentYear = now.getFullYear();
  const currentMonth = now.getMonth();

  for (let month = 0; month < 12; month++) {
    const date = new Date(year, month, 1);
    const monthName = date.toLocaleString('default', { month: 'long' });
    const value = `${year}-${String(month + 1).padStart(2, '0')}`;
    const isCurrent = year === currentYear && month === currentMonth;
    options.push({
      value,
      label: `${monthName} ${year}${isCurrent ? ' (Current)' : ''}`
    });
  }
  return options;
}

/** Leave follows the calendar year, not the financial year. */
export function getCalendarYearRange(year: number): DateRangePreset {
  return {
    startDate: `${year}-01-01`,
    endDate: `${year}-12-31`
  };
}

export function toDateOnlyString(value: string | Date | null | undefined): string | null {
  if (!value) return null;
  if (typeof value === 'string') {
    if (/^\d{4}-\d{2}-\d{2}/.test(value)) {
      return value.substring(0, 10);
    }
  }
  const date = new Date(value);
  if (isNaN(date.getTime())) return null;
  const year = date.getFullYear();
  const month = String(date.getMonth() + 1).padStart(2, '0');
  const day = String(date.getDate()).padStart(2, '0');
  return `${year}-${month}-${day}`;
}

/** Whether a leave overlaps a period: 'ALL', 'YEAR_2026', '2026-03' or 'CUSTOM'. */
export function isLeaveInPeriod(
  leave: { startDate?: string | Date | null; endDate?: string | Date | null },
  period: string,
  customStart?: string | null,
  customEnd?: string | null
): boolean {
  if (!period || period === 'ALL') return true;
  if (!leave || !leave.startDate) return false;

  const leaveStart = toDateOnlyString(leave.startDate);
  const leaveEnd = toDateOnlyString(leave.endDate || leave.startDate);
  if (!leaveStart || !leaveEnd) return false;

  let rangeStart = '';
  let rangeEnd = '';

  if (period.startsWith('YEAR_')) {
    const yearStr = period.replace('YEAR_', '');
    const year = parseInt(yearStr, 10);
    if (isNaN(year)) return true;
    rangeStart = `${year}-01-01`;
    rangeEnd = `${year}-12-31`;
  } else if (period === 'CUSTOM') {
    rangeStart = customStart ? toDateOnlyString(customStart) || '' : '';
    rangeEnd = customEnd ? toDateOnlyString(customEnd) || '' : '';

    if (!rangeStart && !rangeEnd) return true;
    if (rangeStart && !rangeEnd) return leaveEnd >= rangeStart;
    if (!rangeStart && rangeEnd) return leaveStart <= rangeEnd;
  } else if (/^\d{4}-\d{2}$/.test(period)) {
    const [yearStr, monthStr] = period.split('-');
    const year = parseInt(yearStr, 10);
    const month = parseInt(monthStr, 10);
    rangeStart = `${period}-01`;
    const lastDay = new Date(year, month, 0).getDate();
    rangeEnd = `${period}-${String(lastDay).padStart(2, '0')}`;
  } else {
    return true;
  }

  return leaveStart <= rangeEnd && leaveEnd >= rangeStart;
}

export function generateDynamicQuarters(pastCount: number, futureCount: number): SelectOption<string>[] {
  const options: SelectOption<string>[] = [];
  const now = new Date();
  const currentYear = now.getFullYear();
  const currentQuarter = Math.floor(now.getMonth() / 3) + 1; // 1-4

  const quarterMonths: Record<number, string> = {
    1: 'Jan - Mar',
    2: 'Apr - Jun',
    3: 'Jul - Sep',
    4: 'Oct - Dec'
  };

  for (let offset = futureCount; offset >= -pastCount; offset--) {
    let quarter = currentQuarter + offset;
    let year = currentYear;

    while (quarter < 1) {
      quarter += 4;
      year -= 1;
    }
    while (quarter > 4) {
      quarter -= 4;
      year += 1;
    }

    const value = `${year}-Q${quarter}`;
    const isCurrent = offset === 0;
    const label = `Q${quarter} ${year} (${quarterMonths[quarter]})${isCurrent ? ' (Current)' : ''}`;

    options.push({ value, label });
  }

  return options;
}

export function getCurrentMonthValue(): string {
  const now = new Date();
  const year = now.getFullYear();
  const month = String(now.getMonth() + 1).padStart(2, '0');
  return `${year}-${month}`;
}

export function getCurrentQuarterValue(): string {
  const now = new Date();
  const year = now.getFullYear();
  const quarter = Math.floor(now.getMonth() / 3) + 1;
  return `${year}-Q${quarter}`;
}

export function getDatePresetRange(days: number): DateRangePreset {
  const end = new Date();
  const start = new Date(Date.now() - days * 24 * 60 * 60 * 1000);
  const endY = end.getFullYear();
  const endM = String(end.getMonth() + 1).padStart(2, '0');
  const endD = String(end.getDate()).padStart(2, '0');
  const startY = start.getFullYear();
  const startM = String(start.getMonth() + 1).padStart(2, '0');
  const startD = String(start.getDate()).padStart(2, '0');
  return {
    startDate: `${startY}-${startM}-${startD}`,
    endDate: `${endY}-${endM}-${endD}`
  };
}

export function getThisMonthDateRange(): DateRangePreset {
  const now = new Date();
  const year = now.getFullYear();
  const month = String(now.getMonth() + 1).padStart(2, '0');
  const day = String(now.getDate()).padStart(2, '0');
  return {
    startDate: `${year}-${month}-01`,
    endDate: `${year}-${month}-${day}`
  };
}

export function getSprintDateRange(startDate?: string | Date | null, endDate?: string | Date | null): DateRangePreset | null {
  if (!startDate || !endDate) return null;
  return {
    startDate: new Date(startDate).toISOString().split('T')[0],
    endDate: new Date(endDate).toISOString().split('T')[0]
  };
}

/** Such as 2027-01-26, in the time zone of the browser. */
export function toDay(date: Date): string {
  return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}`;
}

/** Midnight of the day that is written there, in every time zone. */
function midnightOf(date: string | Date): Date {
  const midnight = typeof date === 'string' && /^\d{4}-\d{2}-\d{2}/.test(date) ? new Date(`${date.slice(0, 10)}T00:00:00`) : new Date(date);
  midnight.setHours(0, 0, 0, 0);
  return midnight;
}

/**
 * Weekdays from start to end, both included.
 * @param daysOff Public holidays, which do not count.
 */
export function countWorkingDays(startDate: string | Date, endDate: string | Date, daysOff: ReadonlySet<string> = new Set()): number {
  const end = midnightOf(endDate);
  let workingDays = 0;
  for (const day = midnightOf(startDate); day <= end; day.setDate(day.getDate() + 1)) {
    if (day.getDay() % 6 !== 0 && !daysOff.has(toDay(day))) workingDays++;
  }
  return workingDays;
}

/** Like countWorkingDays, but dates that are only a weekend count as one day, because somebody chose them on purpose. */
export function calculateWorkingDays(startDate?: string | Date | null, endDate?: string | Date | null, daysOff: ReadonlySet<string> = new Set()): number {
  if (!startDate || !endDate) return 10;
  if (midnightOf(endDate) < midnightOf(startDate)) return 0;
  return countWorkingDays(startDate, endDate) === 0 ? 1 : countWorkingDays(startDate, endDate, daysOff);
}

/** Hours without evenings, nights and weekends. */
export function calculateWorkingHours(
  startDate?: string | Date | null,
  endDate?: string | Date | null,
  dailyWorkingHours = 8.5,
  workDayStartHour = 9.0
): number {
  if (!startDate || !endDate) return 0;
  const start = new Date(startDate);
  const end = new Date(endDate);
  if (isNaN(start.getTime()) || isNaN(end.getTime()) || end <= start) return 0;

  const workDayEndHour = workDayStartHour + dailyWorkingHours; // 17.5 = 17:30

  const isWorkingDay = (date: Date) => {
    const day = date.getDay();
    return day !== 0 && day !== 6;
  };

  const startDay = new Date(start.getFullYear(), start.getMonth(), start.getDate());
  const endDay = new Date(end.getFullYear(), end.getMonth(), end.getDate());

  const getDayDecimalHours = (date: Date) => date.getHours() + date.getMinutes() / 60 + date.getSeconds() / 3600;

  if (startDay.getTime() === endDay.getTime()) {
    if (!isWorkingDay(start)) return 0;
    const startTod = getDayDecimalHours(start);
    const endTod = getDayDecimalHours(end);
    const effectiveStart = Math.max(workDayStartHour, Math.min(workDayEndHour, startTod));
    const effectiveEnd = Math.max(workDayStartHour, Math.min(workDayEndHour, endTod));
    if (effectiveEnd <= effectiveStart) return 0;
    return Math.round((effectiveEnd - effectiveStart) * 10) / 10;
  }

  let totalHours = 0;

  if (isWorkingDay(start)) {
    const startTod = getDayDecimalHours(start);
    if (startTod < workDayEndHour) {
      const effectiveStart = Math.max(workDayStartHour, startTod);
      totalHours += Math.max(0, workDayEndHour - effectiveStart);
    }
  }

  const current = new Date(startDay);
  current.setDate(current.getDate() + 1);
  while (current < endDay) {
    if (isWorkingDay(current)) {
      totalHours += dailyWorkingHours;
    }
    current.setDate(current.getDate() + 1);
  }

  if (isWorkingDay(end)) {
    const endTod = getDayDecimalHours(end);
    if (endTod > workDayStartHour) {
      const effectiveEnd = Math.min(workDayEndHour, endTod);
      totalHours += Math.max(0, effectiveEnd - workDayStartHour);
    }
  }

  return Math.round(Math.max(0, totalHours) * 10) / 10;
}
