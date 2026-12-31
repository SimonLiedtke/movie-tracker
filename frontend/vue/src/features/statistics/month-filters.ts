import type { MonthlyViewings, MonthsPeriod, Statistics } from '../../core/api/models';

/** The period of a URL. Anything else is dropped: the API answers 400 for a value it does not know. */
export function parsePeriod(value: string | null | undefined): MonthsPeriod | undefined {
  // This year is the default, so it needs no parameter.
  return value === 'allTime' || /^[1-9][0-9]{3}$/.test(value ?? '')
    ? (value as MonthsPeriod)
    : undefined;
}

/**
 * The years the diary covers, newest first, without this one: "This year" stands for it. The selected one is offered even if nothing was logged
 * in it, so that the field shows what the URL says.
 */
export function yearOptions(
  { totals, viewingsPerMonth }: Statistics,
  selected: MonthsPeriod | undefined,
): string[] {
  const years = new Set<string>();
  if (totals.firstViewingOn && totals.lastViewingOn) {
    const first = Number(totals.firstViewingOn.slice(0, 4));
    for (let year = Number(totals.lastViewingOn.slice(0, 4)); year >= first; year--) {
      years.add(String(year));
    }
  }
  // The year of the server, which decides what "this year" is.
  years.delete(String(viewingsPerMonth[0]?.year));
  if (selected && selected !== 'allTime' && selected !== 'thisYear') {
    years.add(selected);
  }
  return [...years].sort().reverse();
}

/** The name of a month, e.g. "November 2026", or only "November" if it stands for that month in all years. */
export function monthLabel({ year, month }: MonthlyViewings): string {
  // Any year will do for the name alone.
  return new Date(year ?? 2000, month - 1, 1).toLocaleDateString('en-US', {
    month: 'long',
    year: year === null ? undefined : 'numeric',
  });
}
