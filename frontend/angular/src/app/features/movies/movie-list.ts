import { Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, ParamMap, Router, RouterLink } from '@angular/router';
import {
  Subject,
  catchError,
  debounceTime,
  distinctUntilChanged,
  forkJoin,
  map,
  of,
  switchMap,
  tap,
} from 'rxjs';
import { DiaryApi, GenresApi, MoviesApi, WatchlistApi } from '../../core/api/api';
import { ApiError, toApiError } from '../../core/api/api-error';
import {
  MovieQuery,
  MovieRef,
  MovieSort,
  MovieSummary,
  PagedResponse,
  TagMatch,
} from '../../core/api/models';
import { yearOf } from '../../shared/dates';
import { ErrorNotification } from '../../shared/error-notification';
import { MoviePicker } from '../../shared/movie-picker';
import { Pagination } from '../../shared/pagination';
import { Poster } from '../../shared/poster';
import { RATING_OPTIONS, Rating } from '../../shared/rating';
import { TagFilter, filterTags } from '../../shared/tags';

const PAGE_SIZE = 24;

const SORT_OPTIONS: { value: MovieSort; label: string }[] = [
  { value: 'title', label: 'Title (A–Z)' },
  { value: '-title', label: 'Title (Z–A)' },
  { value: '-releaseDate', label: 'Newest releases' },
  { value: 'releaseDate', label: 'Oldest releases' },
  { value: '-createdAt', label: 'Recently added' },
  { value: 'createdAt', label: 'First added' },
];

/** Anything else in the URL is dropped: both watched and unwatched movies. */
function parseWatched(value: string | null): boolean | undefined {
  return value === 'true' ? true : value === 'false' ? false : undefined;
}

function parseQuery(params: ParamMap): MovieQuery {
  const number = (key: string) =>
    params.has(key) ? Number(params.get(key)) || undefined : undefined;
  const sort = params.get('sort') as MovieSort | null;
  return {
    search: params.get('search') ?? undefined,
    genreId: number('genreId'),
    tag: filterTags(params.getAll('tag')),
    // "any" is the default, so it is not sent.
    tagMatch: params.get('tagMatch') === 'all' ? 'all' : undefined,
    watched: parseWatched(params.get('watched')),
    yearFrom: number('yearFrom'),
    yearTo: number('yearTo'),
    ratingFrom: number('ratingFrom'),
    ratingTo: number('ratingTo'),
    sort: SORT_OPTIONS.some((option) => option.value === sort) ? sort! : 'title',
    page: number('page') ?? 1,
    pageSize: PAGE_SIZE,
  };
}

@Component({
  selector: 'app-movie-list',
  imports: [RouterLink, Poster, Rating, Pagination, ErrorNotification, MoviePicker, TagFilter],
  templateUrl: './movie-list.html',
})
export class MovieList {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly moviesApi = inject(MoviesApi);

  protected readonly sortOptions = SORT_OPTIONS;
  protected readonly ratingOptions = RATING_OPTIONS;
  protected readonly yearOf = yearOf;
  protected readonly genres = toSignal(
    inject(GenresApi)
      .list()
      .pipe(catchError(() => of([]))),
    {
      initialValue: [],
    },
  );
  /** The tags in the diary and on the watchlist, which the tag filter offers. Those that cannot be loaded are left out. */
  protected readonly knownTags = toSignal(
    forkJoin(
      [inject(DiaryApi), inject(WatchlistApi)].map((api) =>
        api.tags().pipe(catchError(() => of<string[]>([]))),
      ),
    ).pipe(map((tags) => tags.flat())),
    { initialValue: [] },
  );
  protected readonly query = toSignal(this.route.queryParamMap.pipe(map(parseQuery)), {
    requireSync: true,
  });
  /** Whether a filter is set (the sort order and the page are none). */
  protected readonly hasFilter = computed(() => {
    const { search, genreId, tag, watched, yearFrom, yearTo, ratingFrom, ratingTo } = this.query();
    return !!(
      search ||
      genreId ||
      tag ||
      watched !== undefined ||
      yearFrom ||
      yearTo ||
      ratingFrom ||
      ratingTo
    );
  });
  protected readonly result = signal<PagedResponse<MovieSummary> | null>(null);
  protected readonly loading = signal(true);
  protected readonly error = signal<ApiError | null>(null);

  private readonly searchInput = new Subject<string>();

  constructor() {
    this.route.queryParamMap
      .pipe(
        map(parseQuery),
        tap(() => this.loading.set(true)),
        switchMap((query) =>
          this.moviesApi.list(query).pipe(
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
        this.result.set(result);
        this.loading.set(false);
      });

    this.searchInput
      .pipe(debounceTime(300), distinctUntilChanged(), takeUntilDestroyed())
      // Not trimmed here: the input shows the URL value, so trimming would eat spaces while typing.
      .subscribe((search) => this.updateQuery({ search: search || undefined }, true));
  }

  protected openMovie(movie: MovieRef): void {
    this.router.navigate(['/movies', movie.id]);
  }

  protected onSearch(value: string): void {
    this.searchInput.next(value);
  }

  protected onFilter(
    key: 'genreId' | 'watched' | 'yearFrom' | 'yearTo' | 'ratingFrom' | 'ratingTo' | 'sort',
    value: string,
  ): void {
    this.updateQuery({ [key]: value || undefined });
  }

  protected onTags(tags: string[]): void {
    this.updateQuery({ tag: tags.length ? tags : undefined });
  }

  protected onTagMatch(match: TagMatch): void {
    this.updateQuery({ tagMatch: match === 'all' ? 'all' : undefined });
  }

  protected goToPage(page: number): void {
    this.router.navigate([], { queryParams: { page }, queryParamsHandling: 'merge' });
  }

  protected clearFilters(): void {
    this.router.navigate([]);
  }

  /** Changing a filter starts again at page 1. */
  private updateQuery(
    changes: Partial<Record<keyof MovieQuery, string | number | string[] | undefined>>,
    replaceUrl = false,
  ): void {
    this.router.navigate([], {
      queryParams: { ...changes, page: undefined },
      queryParamsHandling: 'merge',
      replaceUrl,
    });
  }
}
