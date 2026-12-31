import type {
  DiaryQuery,
  MissingMovieData,
  MonthlyViewings,
  Statistics,
  StatisticsPeriod,
  StatisticsQuery,
  WeekdayViewings,
} from '../../core/api/models';

/** The period of a URL. Anything else is dropped: the API answers 400 for a value it does not know. */
export function parsePeriod(value: string | null | undefined): StatisticsPeriod | undefined {
  // This year is the default, so it needs no parameter.
  return value === 'allTime' || /^[1-9][0-9]{3}$/.test(value ?? '')
    ? (value as StatisticsPeriod)
    : undefined;
}

/**
 * The years the diary covers, newest first, without this one: "This year" stands for it. The selected one is offered even if nothing was logged
 * in it, so that the field shows what the URL says.
 */
export function yearOptions(
  { totals, thisYear }: Statistics,
  selected: StatisticsPeriod | undefined,
): string[] {
  const years = new Set<string>();
  if (totals.firstViewingOn && totals.lastViewingOn) {
    const first = Number(totals.firstViewingOn.slice(0, 4));
    for (let year = Number(totals.lastViewingOn.slice(0, 4)); year >= first; year--) {
      years.add(String(year));
    }
  }
  years.delete(String(thisYear));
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

/** The name of a weekday, e.g. "Monday". */
export function weekdayLabel({ weekday }: WeekdayViewings): string {
  // January 1, 2024 was a Monday, so the first week of that month has the days in order.
  return new Date(2024, 0, weekday).toLocaleDateString('en-US', { weekday: 'long' });
}

/**
 * The filters of the diary that list the viewings that a part of the statistics leaves out, because
 * their movie does not say what is counted there.
 */
export function diaryFilters(
  missing: MissingMovieData,
  { viewingsPerMonth }: Statistics,
  { tag, tagMatch }: StatisticsQuery,
): Pick<DiaryQuery, 'missing' | 'from' | 'to' | 'tag' | 'tagMatch'> {
  // The months say which year is counted; they have none if it is all of them.
  const year = viewingsPerMonth[0]?.year;
  return {
    missing,
    from: year ? `${year}-01-01` : undefined,
    to: year ? `${year}-12-31` : undefined,
    tag,
    tagMatch: tag && tagMatch,
  };
}
