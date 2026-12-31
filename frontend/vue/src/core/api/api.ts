import type { AxiosResponse } from 'axios';
import { inject, type InjectionKey } from 'vue';
import type { Http } from './http';
import { toSearchParams } from './http-params';
import type {
  ActivityLogEntry,
  DiaryEntry,
  DiaryEntryRequest,
  DiaryQuery,
  DiaryShare,
  Genre,
  ImportJob,
  MonthlyViewings,
  MonthlyViewingsQuery,
  Movie,
  MovieQuery,
  MovieRequest,
  MovieSearchResponse,
  MovieSummary,
  PageQuery,
  PagedResponse,
  SharedDiary,
  Statistics,
  WatchlistItem,
  WatchlistPage,
  WatchlistQuery,
} from './models';

const BASE = '/api';

/** What the server answered, without the response's status and headers. */
const body = async <T>(response: Promise<AxiosResponse<T>>): Promise<T> => (await response).data;

function createGenresApi(http: Http) {
  // Genres are seeded and do not change at runtime, so one request per session is enough.
  let genres: Promise<Genre[]> | null = null;

  return {
    list(): Promise<Genre[]> {
      genres ??= body(http.get<Genre[]>(`${BASE}/genres`)).catch((error: unknown) => {
        genres = null; // Try again the next time.
        throw error;
      });
      return genres;
    },
  };
}

function createMoviesApi(http: Http) {
  return {
    /** The user's movies: added manually, logged or on the watchlist. */
    list(query: MovieQuery = {}): Promise<PagedResponse<MovieSummary>> {
      return body(
        http.get<PagedResponse<MovieSummary>>(`${BASE}/movies`, { params: toSearchParams(query) }),
      );
    },

    /** Finds movies to log or watchlist: the user's manual movies and TMDB's results. */
    search(query: string): Promise<MovieSearchResponse> {
      return body(
        http.get<MovieSearchResponse>(`${BASE}/movies/search`, {
          params: toSearchParams({ query }),
        }),
      );
    },

    /** Makes a TMDB movie available for diary and watchlist. Returns the existing movie if it was imported before. */
    importFromTmdb(tmdbId: number): Promise<Movie> {
      return body(http.post<Movie>(`${BASE}/movies/tmdb/${tmdbId}`));
    },

    get(id: string): Promise<Movie> {
      return body(http.get<Movie>(`${BASE}/movies/${id}`));
    },

    /** Adds a movie manually. Only the signed-in user sees it. */
    create(request: MovieRequest): Promise<Movie> {
      return body(http.post<Movie>(`${BASE}/movies`, request));
    },

    update(id: string, request: MovieRequest): Promise<Movie> {
      return body(http.put<Movie>(`${BASE}/movies/${id}`, request));
    },

    delete(id: string): Promise<void> {
      return body(http.delete<void>(`${BASE}/movies/${id}`));
    },

    /**
     * Sets the poster of a manually added movie from an image file (the formats and the size limit are those of `PUT /api/movies/{movieId}/poster`),
     * replacing its previous poster. Returns the movie, whose `posterUrl` is then the image's URL.
     */
    uploadPoster(id: string, file: File): Promise<Movie> {
      const form = new FormData();
      form.append('file', file);
      return body(http.put<Movie>(`${BASE}/movies/${id}/poster`, form));
    },

    diaryEntries(id: string): Promise<DiaryEntry[]> {
      return body(http.get<DiaryEntry[]>(`${BASE}/movies/${id}/diary-entries`));
    },
  };
}

function createDiaryApi(http: Http) {
  return {
    list({ tagMatch, ...query }: DiaryQuery = {}): Promise<PagedResponse<DiaryEntry>> {
      return body(
        http.get<PagedResponse<DiaryEntry>>(`${BASE}/diary-entries`, {
          params: toSearchParams({
            ...query,
            // The match mode means nothing without tags.
            tagMatch: query.tag?.length ? tagMatch : undefined,
          }),
        }),
      );
    },

    /** The different tags in the diary, alphabetically: what the tag filter can offer. */
    tags(): Promise<string[]> {
      return body(http.get<string[]>(`${BASE}/diary-entries/tags`));
    },

    get(id: string): Promise<DiaryEntry> {
      return body(http.get<DiaryEntry>(`${BASE}/diary-entries/${id}`));
    },

    create(request: DiaryEntryRequest): Promise<DiaryEntry> {
      return body(http.post<DiaryEntry>(`${BASE}/diary-entries`, request));
    },

    update(id: string, request: DiaryEntryRequest): Promise<DiaryEntry> {
      return body(http.put<DiaryEntry>(`${BASE}/diary-entries/${id}`, request));
    },

    delete(id: string): Promise<void> {
      return body(http.delete<void>(`${BASE}/diary-entries/${id}`));
    },
  };
}

function createDiaryShareApi(http: Http) {
  return {
    /** The share of the user's diary. Fails with 404 while they have never shared it. */
    get(): Promise<DiaryShare> {
      return body(http.get<DiaryShare>(`${BASE}/diary-share`));
    },

    /**
     * Turns the link on or off, creating it with a token the first time. The token survives being turned off,
     * so turning the share on again hands out the same link.
     */
    setEnabled(isEnabled: boolean): Promise<DiaryShare> {
      return body(http.put<DiaryShare>(`${BASE}/diary-share`, { isEnabled }));
    },

    /** Puts a new token in the link, which makes every link handed out so far stop working. */
    regenerate(): Promise<DiaryShare> {
      return body(http.post<DiaryShare>(`${BASE}/diary-share/token`, null));
    },
  };
}

function createSharedDiaryApi(http: Http) {
  return {
    /** A diary somebody shared by link. Needs no session; 404 if the link is unknown or turned off. */
    get(token: string, query: PageQuery = {}): Promise<SharedDiary> {
      return body(
        http.get<SharedDiary>(`${BASE}/shared-diaries/${encodeURIComponent(token)}`, {
          params: toSearchParams(query),
        }),
      );
    },
  };
}

function createWatchlistApi(http: Http) {
  return {
    list({
      genreIds,
      genreMatch,
      releasedFrom,
      releasedTo,
      addedFrom,
      addedTo,
      runtimeFrom,
      runtimeTo,
      search,
      tag,
      tagMatch,
      watched,
      ...paging
    }: WatchlistQuery = {}): Promise<WatchlistPage> {
      const filtered = genreIds !== undefined && genreIds.length > 0;
      return body(
        http.get<WatchlistPage>(`${BASE}/watchlist`, {
          params: toSearchParams({
            ...paging,
            genreId: genreIds,
            genreMatch: filtered ? (genreMatch ?? 'any') : undefined,
            releasedFrom,
            releasedTo,
            addedFrom,
            addedTo,
            runtimeFrom,
            runtimeTo,
            search: search?.trim(),
            tag,
            tagMatch: tag?.length ? tagMatch : undefined,
            watched,
          }),
        }),
      );
    },

    /** The different tags on the watchlist, alphabetically: what the tag filter can offer. */
    tags(): Promise<string[]> {
      return body(http.get<string[]>(`${BASE}/watchlist/tags`));
    },

    /** Adds the movie to the watchlist, or replaces its note and tags if it is already on it. */
    put(movieId: string, note: string | null, tags: string[] = []): Promise<WatchlistItem> {
      return body(http.put<WatchlistItem>(`${BASE}/watchlist/${movieId}`, { note, tags }));
    },

    remove(movieId: string): Promise<void> {
      return body(http.delete<void>(`${BASE}/watchlist/${movieId}`));
    },
  };
}

function createLetterboxdImportApi(http: Http) {
  return {
    /** Uploads the ZIP archive of a Letterboxd export. The import runs on the server in the background. */
    start(file: File): Promise<ImportJob> {
      const form = new FormData();
      form.append('file', file);
      return body(http.post<ImportJob>(`${BASE}/imports/letterboxd`, form));
    },

    /** The progress of an import, or its result. 404 if the server does not know the import (any more). */
    get(id: string): Promise<ImportJob> {
      return body(http.get<ImportJob>(`${BASE}/imports/letterboxd/${id}`));
    },
  };
}

function createStatisticsApi(http: Http) {
  return {
    /** What the user's diary adds up to. */
    get(): Promise<Statistics> {
      return body(http.get<Statistics>(`${BASE}/statistics`));
    },

    /** The viewings per month of a period, oldest first, including the months without a viewing. */
    viewingsPerMonth({ tagMatch, ...query }: MonthlyViewingsQuery = {}): Promise<
      MonthlyViewings[]
    > {
      return body(
        http.get<MonthlyViewings[]>(`${BASE}/statistics/viewings-per-month`, {
          // The match mode means nothing without tags.
          params: toSearchParams({ ...query, tagMatch: query.tag?.length ? tagMatch : undefined }),
        }),
      );
    },
  };
}

function createActivityLogApi(http: Http) {
  return {
    /** What the user did that modified the database, most recent first. */
    list(query: PageQuery = {}): Promise<PagedResponse<ActivityLogEntry>> {
      return body(
        http.get<PagedResponse<ActivityLogEntry>>(`${BASE}/activity-log`, {
          params: toSearchParams(query),
        }),
      );
    },
  };
}

/** Typed clients for the API's endpoints. */
export function createApi(http: Http) {
  return {
    genres: createGenresApi(http),
    movies: createMoviesApi(http),
    diary: createDiaryApi(http),
    diaryShare: createDiaryShareApi(http),
    sharedDiary: createSharedDiaryApi(http),
    watchlist: createWatchlistApi(http),
    letterboxdImport: createLetterboxdImportApi(http),
    activityLog: createActivityLogApi(http),
    statistics: createStatisticsApi(http),
  };
}

export type Api = ReturnType<typeof createApi>;

export const apiKey: InjectionKey<Api> = Symbol('api');

/** The API clients, for components (provided by the app, see `createMovieTrackerApp`). */
export function useApi(): Api {
  const api = inject(apiKey);
  if (!api) {
    throw new Error('The API clients are not provided.');
  }
  return api;
}
