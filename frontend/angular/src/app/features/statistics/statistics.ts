import { Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, ParamMap, Params, Router, RouterLink } from '@angular/router';
import { catchError, distinctUntilChanged, map, of, switchMap, tap } from 'rxjs';
import { StatisticsApi } from '../../core/api/api';
import { ApiError, toApiError } from '../../core/api/api-error';
import {
  MonthlyViewings,
  MonthlyViewingsQuery,
  RuntimeViewings,
  Statistics as StatisticsData,
  TagMatch,
} from '../../core/api/models';
import { formatDate, formatMonth } from '../../shared/dates';
import { ErrorNotification } from '../../shared/error-notification';
import { formatRating } from '../../shared/rating';
import { TagFilter, filterTags } from '../../shared/tags';
import { parsePeriod, yearOptions } from './month-filters';

/** How many tags are shown at first: enough to see a habit, few enough to read. */
const TOP_TAGS = 10;

/** The filters of the viewings per month, from the URL. */
function parseQuery(params: ParamMap): MonthlyViewingsQuery {
  return {
    period: parsePeriod(params.get('period')),
    tag: filterTags(params.getAll('tag')),
    tagMatch: params.get('tagMatch') === 'all' ? 'all' : undefined,
  };
}

/** What the request depends on: the match mode means nothing without tags. */
function requestKey(query: MonthlyViewingsQuery): string {
  return JSON.stringify({ ...query, tagMatch: query.tag ? query.tagMatch : undefined });
}

@Component({
  selector: 'app-statistics',
  imports: [RouterLink, ErrorNotification, TagFilter],
  templateUrl: './statistics.html',
})
export class Statistics {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly statisticsApi = inject(StatisticsApi);

  protected readonly formatMonth = formatMonth;
  protected readonly formatDate = formatDate;
  protected readonly formatRating = formatRating;
  protected readonly statistics = signal<StatisticsData | null>(null);
  protected readonly loading = signal(true);
  protected readonly error = signal<ApiError | null>(null);

  /** The filters of the viewings per month; the rest of the page is about the whole diary. */
  protected readonly query = toSignal(this.route.queryParamMap.pipe(map(parseQuery)), {
    requireSync: true,
  });
  protected readonly years = computed(() => {
    const statistics = this.statistics();
    return statistics ? yearOptions(statistics, this.query().period) : [];
  });
  protected readonly tagNames = computed(() => (this.statistics()?.tags ?? []).map((t) => t.tag));
  /** The answer for the filters; "unfiltered" without any, as the statistics have those months already. */
  private readonly filteredMonths = signal<MonthlyViewings[] | 'unfiltered'>([]);
  protected readonly loadingMonths = signal(false);
  protected readonly months = computed(() => {
    const filtered = this.filteredMonths();
    return filtered === 'unfiltered' ? (this.statistics()?.viewingsPerMonth ?? []) : filtered;
  });

  /** Bars are drawn against the busiest row, so the tallest one always fills its track. */
  protected readonly mostPerMonth = computed(() => this.most(this.months()));
  protected readonly mostPerRating = computed(() => this.most(this.statistics()?.ratings));
  protected readonly mostPerGenre = computed(() => this.most(this.statistics()?.genres));
  protected readonly mostPerDecade = computed(() => this.most(this.statistics()?.decades));
  protected readonly mostPerRuntime = computed(() => this.most(this.statistics()?.runtimes));
  protected readonly mostPerTag = computed(() => this.most(this.statistics()?.tags));

  protected readonly topTags = TOP_TAGS;
  protected readonly showAllTags = signal(false);
  /** The tags come most used first, so the first ones are the top ones. */
  protected readonly shownTags = computed(() => {
    const tags = this.statistics()?.tags ?? [];
    return this.showAllTags() ? tags : tags.slice(0, TOP_TAGS);
  });

  /** Whole hours, which is how long a diary is talked about. */
  protected readonly hours = computed(() =>
    Math.round((this.statistics()?.totals.runtimeMinutes ?? 0) / 60),
  );

  constructor() {
    this.statisticsApi.get().subscribe({
      next: (statistics) => {
        this.statistics.set(statistics);
        this.loading.set(false);
      },
      error: (error: unknown) => {
        this.error.set(toApiError(error));
        this.loading.set(false);
      },
    });

    this.route.queryParamMap
      .pipe(
        map(parseQuery),
        distinctUntilChanged((a, b) => requestKey(a) === requestKey(b)),
        tap(() => this.loadingMonths.set(true)),
        switchMap((query) =>
          query.period || query.tag
            ? this.statisticsApi.viewingsPerMonth(query).pipe(
                catchError((error: unknown) => {
                  this.error.set(toApiError(error));
                  return of([]);
                }),
              )
            : of('unfiltered' as const),
        ),
        takeUntilDestroyed(),
      )
      .subscribe((months) => {
        this.filteredMonths.set(months);
        this.loadingMonths.set(false);
      });
  }

  protected onPeriod(period: string): void {
    this.updateFilter({ period: period || undefined });
  }

  protected onTags(tags: string[]): void {
    this.updateFilter({ tag: tags.length ? tags : undefined });
  }

  protected onTagMatch(match: TagMatch): void {
    // "any" is the default, so it needs no parameter.
    this.updateFilter({ tagMatch: match === 'all' ? 'all' : undefined });
  }

  private updateFilter(queryParams: Params): void {
    this.router.navigate([], { queryParams, queryParamsHandling: 'merge' });
  }

  /** A runtime band as it is read, from the bounds the API describes it with. */
  protected runtimeLabel(band: RuntimeViewings): string {
    if (band.toMinutes === null) {
      return `${band.fromMinutes} min and up`;
    }
    return band.fromMinutes === 0
      ? `Under ${band.toMinutes} min`
      : `${band.fromMinutes}–${band.toMinutes} min`;
  }

  /** The rating in stars, as it is shown, from the half stars the API counts in. */
  protected stars(halfStars: number | null): string {
    return halfStars === null ? '–' : (halfStars / 2).toFixed(1);
  }

  private most(rows: { viewings: number }[] | undefined): number {
    // At least one, so that a diary without a viewing does not divide by zero.
    return Math.max(1, ...(rows ?? []).map((row) => row.viewings));
  }
}
