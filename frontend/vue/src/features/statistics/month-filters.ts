import type { MonthsPeriod, Statistics } from '../../core/api/models';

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
  years.delete(viewingsPerMonth[0]?.month.slice(0, 4));
  if (selected && selected !== 'allTime' && selected !== 'thisYear') {
    years.add(selected);
  }
  return [...years].sort().reverse();
}
