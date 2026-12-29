import { Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, ParamMap, Router, RouterLink } from '@angular/router';
import { Subject, catchError, map, of, startWith, switchMap, tap } from 'rxjs';
import { DiaryApi } from '../../core/api/api';
import { ApiError, toApiError } from '../../core/api/api-error';
import {
  DiaryEntry,
  DiaryQuery,
  MissingMovieData,
  PagedResponse,
  TagMatch,
} from '../../core/api/models';
import { formatDate, formatDay, formatMonth, yearOf } from '../../shared/dates';
import { ErrorNotification } from '../../shared/error-notification';
import { Pagination } from '../../shared/pagination';
import { RATING_OPTIONS, Rating } from '../../shared/rating';
import { TagFilter, Tags, filterTags } from '../../shared/tags';

const PAGE_SIZE = 25;

/** What the filter offers, and the only values the API accepts. */
const MISSING_OPTIONS = [
  { value: 'releaseDate', label: 'Release date' },
  { value: 'runtime', label: 'Runtime' },
  { value: 'genre', label: 'Genre' },
] as const satisfies readonly { value: MissingMovieData; label: string }[];

/** Anything else in the URL is dropped: the API answers 400 for a value it does not know. */
function parseMissing(value: string | null): MissingMovieData | undefined {
  return MISSING_OPTIONS.find((option) => option.value === value)?.value;
}

function parseQuery(params: ParamMap): DiaryQuery {
  return {
    from: params.get('from') ?? undefined,
    to: params.get('to') ?? undefined,
    tag: filterTags(params.getAll('tag')),
    // "any" is the default, so it is not sent.
    tagMatch: params.get('tagMatch') === 'all' ? 'all' : undefined,
    ratingFrom: Number(params.get('ratingFrom')) || undefined,
    ratingTo: Number(params.get('ratingTo')) || undefined,
    missing: parseMissing(params.get('missing')),
    untagged: params.get('untagged') === 'true' || undefined,
    page: Number(params.get('page')) || 1,
    pageSize: PAGE_SIZE,
  };
}

interface MonthGroup {
  /** "YYYY-MM" */
  key: string;
  label: string;
  entries: DiaryEntry[];
}

@Component({
  selector: 'app-diary-list',
  imports: [RouterLink, Rating, Pagination, ErrorNotification, Tags, TagFilter],
  templateUrl: './diary-list.html',
})
export class DiaryList {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly diaryApi = inject(DiaryApi);

  protected readonly ratingOptions = RATING_OPTIONS;
  protected readonly missingOptions = MISSING_OPTIONS;
  protected readonly yearOf = yearOf;
  protected readonly formatDay = formatDay;
  protected readonly query = toSignal(this.route.queryParamMap.pipe(map(parseQuery)), {
    requireSync: true,
  });
  protected readonly result = signal<PagedResponse<DiaryEntry> | null>(null);
  /** The current page's entries grouped by month, in the order the API returned them. */
  protected readonly groups = computed<MonthGroup[]>(() => {
    const groups: MonthGroup[] = [];
    for (const entry of this.result()?.items ?? []) {
      const key = entry.watchedOn.slice(0, 7);
      let group = groups.at(-1);
      if (group?.key !== key) {
        group = { key, label: formatMonth(entry.watchedOn), entries: [] };
        groups.push(group);
      }
      group.entries.push(entry);
    }
    return groups;
  });
  protected readonly loading = signal(true);
  protected readonly error = signal<ApiError | null>(null);

  private readonly reload = new Subject<void>();
  private readonly reloadTags = new Subject<void>();
  /** The tags in the diary, which the tag filter offers. If they cannot be loaded, it offers none. */
  protected readonly knownTags = toSignal(
    this.reloadTags.pipe(
      startWith(undefined),
      switchMap(() => this.diaryApi.tags().pipe(catchError(() => of([] as string[])))),
    ),
    { initialValue: [] as string[] },
  );

  constructor() {
    this.route.queryParamMap
      .pipe(
        map(parseQuery),
        switchMap((query) =>
          this.reload.pipe(
            startWith(undefined),
            map(() => query),
          ),
        ),
        tap(() => this.loading.set(true)),
        switchMap((query) =>
          this.diaryApi.list(query).pipe(
            tap(() => this.error.set(null)),
            catchError((error) => {
              this.error.set(toApiError(error));
              return of(null);
            }),
          ),
        ),
        takeUntilDestroyed(),
      )
      .subscribe((result) => {
        // E.g. after deleting the only entry on the last page.
        if (result && result.items.length === 0 && result.page > 1) {
          this.goToPage(Math.max(1, Math.ceil(result.totalCount / result.pageSize)));
          return;
        }
        this.result.set(result);
        this.loading.set(false);
      });
  }

  protected onFilter(
    key: 'from' | 'to' | 'ratingFrom' | 'ratingTo' | 'missing',
    value: string,
  ): void {
    this.router.navigate([], {
      queryParams: { [key]: value || undefined, page: undefined },
      queryParamsHandling: 'merge',
    });
  }

  protected onTags(tags: string[]): void {
    this.router.navigate([], {
      // An entry with a tag is not untagged, so together they would match nothing.
      queryParams: { tag: tags.length ? tags : undefined, untagged: undefined, page: undefined },
      queryParamsHandling: 'merge',
    });
  }

  protected onUntagged(untagged: boolean): void {
    this.router.navigate([], {
      queryParams: untagged
        ? { untagged: true, tag: undefined, tagMatch: undefined, page: undefined }
        : { untagged: undefined, page: undefined },
      queryParamsHandling: 'merge',
    });
  }

  protected onTagMatch(match: TagMatch): void {
    this.router.navigate([], {
      queryParams: { tagMatch: match === 'all' ? 'all' : undefined, page: undefined },
      queryParamsHandling: 'merge',
    });
  }

  /** Whether a filter other than the period and the page is set. */
  protected readonly hasFilterBesidesPeriod = computed(() => {
    const { tag, ratingFrom, ratingTo, missing, untagged } = this.query();
    return !!(tag || ratingFrom || ratingTo || missing || untagged);
  });

  /** Whether a filter other than the page is set. */
  protected readonly hasFilter = computed(
    () => !!(this.query().from || this.query().to || this.hasFilterBesidesPeriod()),
  );

  protected clearFilters(): void {
    this.router.navigate([]);
  }

  protected goToPage(page: number): void {
    this.router.navigate([], { queryParams: { page }, queryParamsHandling: 'merge' });
  }

  protected deleteEntry(entry: DiaryEntry): void {
    if (
      !confirm(
        `Delete the diary entry for "${entry.movie.title}" from ${formatDate(entry.watchedOn)}?`,
      )
    ) {
      return;
    }
    this.diaryApi.delete(entry.id).subscribe({
      next: () => {
        this.reload.next();
        this.reloadTags.next();
      },
      error: (error) => this.error.set(toApiError(error)),
    });
  }
}
