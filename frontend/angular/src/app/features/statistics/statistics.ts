import { Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, ParamMap, Params, Router, RouterLink } from '@angular/router';
import { catchError, distinctUntilChanged, map, of, switchMap, tap } from 'rxjs';
import { StatisticsApi } from '../../core/api/api';
import { ApiError, toApiError } from '../../core/api/api-error';
import {
  MissingMovieData,
  RuntimeViewings,
  Statistics as StatisticsData,
  StatisticsQuery,
  TagMatch,
} from '../../core/api/models';
import { formatDate } from '../../shared/dates';
import { ErrorNotification } from '../../shared/error-notification';
import { formatRating } from '../../shared/rating';
import { TagFilter, filterTags } from '../../shared/tags';
import { diaryFilters, monthLabel, parsePeriod, weekdayLabel, yearOptions } from './filters';

/** How many tags are shown at first: enough to see a habit, few enough to read. */
const TOP_TAGS = 10;

/** The filters, from the URL. */
function parseQuery(params: ParamMap): StatisticsQuery {
  return {
    period: parsePeriod(params.get('period')),
    tag: filterTags(params.getAll('tag')),
    tagMatch: params.get('tagMatch') === 'all' ? 'all' : undefined,
  };
}

/** What the request depends on: the match mode means nothing without tags. */
function requestKey(query: StatisticsQuery): string {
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

  protected readonly monthLabel = monthLabel;
  protected readonly weekdayLabel = weekdayLabel;
  protected readonly formatDate = formatDate;
  protected readonly formatRating = formatRating;
  protected readonly statistics = signal<StatisticsData | null>(null);
  protected readonly loading = signal(true);
  /** Whether there is no answer for the filters. The totals and the filters are still there then. */
  protected readonly failed = signal(false);
  protected readonly error = signal<ApiError | null>(null);

  /** The filters of everything but the totals, which are those of the whole diary. */
  protected readonly query = toSignal(this.route.queryParamMap.pipe(map(parseQuery)), {
    requireSync: true,
  });
  protected readonly years = computed(() => {
    const statistics = this.statistics();
    return statistics ? yearOptions(statistics, this.query().period) : [];
  });

  /** Bars are drawn against the busiest row, so the tallest one always fills its track. */
  protected readonly mostPerMonth = computed(() => this.most(this.statistics()?.viewingsPerMonth));
  protected readonly mostPerWeekday = computed(() =>
    this.most(this.statistics()?.viewingsPerWeekday),
  );
  protected readonly mostPerRating = computed(() => this.most(this.statistics()?.ratings));
  protected readonly mostPerGenre = computed(() => this.most(this.statistics()?.genres));
  protected readonly mostPerDecade = computed(() => this.most(this.statistics()?.decades));
  protected readonly mostPerRuntime = computed(() => this.most(this.statistics()?.runtimes));
  protected readonly mostPerTag = computed(() => this.most(this.statistics()?.tags));

  protected readonly ratedViewings = computed(() => this.total(this.statistics()?.ratings));
  protected readonly viewingsWithRuntime = computed(() => this.total(this.statistics()?.runtimes));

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
    this.route.queryParamMap
      .pipe(
        map(parseQuery),
        distinctUntilChanged((a, b) => requestKey(a) === requestKey(b)),
        tap(() => this.loading.set(true)),
        switchMap((query) =>
          this.statisticsApi.get(query).pipe(
            tap(() => this.error.set(null)),
            catchError((error: unknown) => {
              this.error.set(toApiError(error));
              return of(null);
            }),
          ),
        ),
        takeUntilDestroyed(),
      )
      .subscribe((statistics) => {
        // The previous answer stays, for the totals and the filters.
        this.statistics.update((previous) => statistics ?? previous);
        this.failed.set(!statistics);
        this.loading.set(false);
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

  /** The filters of the diary that list the viewings which a view leaves out. */
  protected missingIn(statistics: StatisticsData, missing: MissingMovieData): Params {
    return diaryFilters(missing, statistics, this.query());
  }

  private total(rows: { viewings: number }[] | undefined): number {
    return (rows ?? []).reduce((sum, row) => sum + row.viewings, 0);
  }

  private most(rows: { viewings: number }[] | undefined): number {
    // At least one, so that a diary without a viewing does not divide by zero.
    return Math.max(1, ...(rows ?? []).map((row) => row.viewings));
  }
}
