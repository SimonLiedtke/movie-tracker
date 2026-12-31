// TypeScript mirror of the backend contracts (backend/src/MovieTracker.Api/Contracts).
// Dates without time (DateOnly) are ISO strings like "2026-10-31".

export interface PagedResponse<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export interface Genre {
  id: number;
  name: string;
}

export interface MovieRef {
  id: string;
  title: string;
  releaseDate: string | null;
  posterUrl: string | null;
}

export interface MovieSummary extends MovieRef {
  genres: Genre[];
  /** Half stars: 1 = 0.5 stars, 10 = 5 stars. */
  latestRating: number | null;
  watchCount: number;
  onWatchlist: boolean;
  /** Those of the diary entries for the movie and of its watchlist item, alphabetical. */
  tags: string[];
}

export interface Movie extends Omit<MovieSummary, 'tags'> {
  originalTitle: string | null;
  runtimeMinutes: number | null;
  overview: string | null;
  /** Set for movies from TMDB (shared, read-only). Null for movies the user added manually (private, editable). */
  tmdbId: number | null;
  lastWatchedOn: string | null;
  createdAt: string;
}

export interface MovieRequest {
  title: string;
  originalTitle: string | null;
  releaseDate: string | null;
  runtimeMinutes: number | null;
  overview: string | null;
  posterUrl: string | null;
  genreIds: number[];
}

/**
 * A search hit: one of the user's manually added movies (movieId set, tmdbId null)
 * or a TMDB movie (tmdbId set; movieId only if it was imported before).
 */
export interface MovieSearchResult {
  movieId: string | null;
  tmdbId: number | null;
  title: string;
  originalTitle: string | null;
  releaseDate: string | null;
  posterUrl: string | null;
}

export interface MovieSearchResponse {
  items: MovieSearchResult[];
  /** False if the server has no TMDB access or TMDB is down: the items are then only manual movies. */
  tmdbAvailable: boolean;
}

export type MovieSort =
  'title' | '-title' | 'releaseDate' | '-releaseDate' | 'createdAt' | '-createdAt';

export interface MovieQuery {
  search?: string;
  genreId?: number;
  /** Only movies with these tags in the diary or on the watchlist (case does not matter), see `tagMatch`. */
  tag?: string[];
  /** How the tags are combined. Default: `any`. */
  tagMatch?: TagMatch;
  /** True: only movies in the diary; false: only movies that are not. */
  watched?: boolean;
  /** Only movies released in this year or later. Movies without a release date do not match. */
  yearFrom?: number;
  /** Only movies released in this year or earlier. Movies without a release date do not match. */
  yearTo?: number;
  /** Only movies whose latest rating is at least this, in half stars (1-10). Unrated movies do not match. */
  ratingFrom?: number;
  /** Only movies whose latest rating is at most this, in half stars (1-10). Unrated movies do not match. */
  ratingTo?: number;
  sort?: MovieSort;
  page?: number;
  pageSize?: number;
}

export interface DiaryEntry {
  id: string;
  movie: MovieRef;
  watchedOn: string;
  /** Half stars: 1 = 0.5 stars, 10 = 5 stars. */
  rating: number | null;
  review: string | null;
  isRewatch: boolean;
  liked: boolean;
  /** Normalized by the server: lower case, alphabetical. */
  tags: string[];
  createdAt: string;
}

export interface DiaryEntryRequest {
  movieId: string;
  watchedOn: string;
  rating: number | null;
  review: string | null;
  isRewatch: boolean;
  liked: boolean;
  tags: string[];
}

/** Something a movie may not say, which leaves its viewings out of a part of the statistics. */
export type MissingMovieData = 'releaseDate' | 'runtime' | 'genre';

export interface DiaryQuery {
  from?: string;
  to?: string;
  movieId?: string;
  /** Only entries with these tags (case does not matter), see `tagMatch`. */
  tag?: string[];
  /** How the tags are combined. Default: `any`. */
  tagMatch?: TagMatch;
  /** Only entries rated at least this, in half stars (1-10). Unrated entries do not match. */
  ratingFrom?: number;
  /** Only entries rated at most this, in half stars (1-10). Unrated entries do not match. */
  ratingTo?: number;
  /** Only entries whose movie does not say this. */
  missing?: MissingMovieData;
  /** Only entries without any tags. Together with `tag`, nothing matches. */
  untagged?: boolean;
  page?: number;
  pageSize?: number;
}

/**
 * The share link of the signed-in user's diary. `token` is the secret of the link, so treat it like a password:
 * whoever has it reads the whole diary. The link is `<origin>/shared/diary/<token>`.
 */
export interface DiaryShare {
  token: string;
  /** Whether the link works. While false, the diary is private and the link reads as unknown. */
  isEnabled: boolean;
  createdAt: string;
  /** When the share was last turned on or off, or given a new token. */
  updatedAt: string;
}

/** A diary somebody shared by link, as a visitor of the link sees it. */
export interface SharedDiary {
  /** The display name of the diary's owner. */
  ownerName: string;
  entries: PagedResponse<DiaryEntry>;
}

export interface WatchlistItem {
  movie: MovieRef;
  addedAt: string;
  note: string | null;
  /** Normalized by the server: lower case, alphabetical. */
  tags: string[];
  /** The movie's genres, alphabetically. */
  genres: Genre[];
  /** The movie's runtime in minutes; null if unknown. */
  runtimeMinutes: number | null;
}

/** A page of the watchlist. */
export interface WatchlistPage extends PagedResponse<WatchlistItem> {
  /** The number of items on the watchlist, whatever the filter; `totalCount` counts the matching ones. */
  unfilteredCount: number;
}

export type ActivityType =
  | 'diaryEntryAdded'
  | 'diaryEntryUpdated'
  | 'diaryEntryDeleted'
  | 'diaryShareEnabled'
  | 'diaryShareDisabled'
  | 'diaryShareLinkReplaced'
  | 'watchlistItemAdded'
  | 'watchlistNoteChanged'
  | 'watchlistTagsChanged'
  | 'watchlistItemRemoved'
  | 'movieImported'
  | 'movieAdded'
  | 'movieUpdated'
  | 'movieDeleted'
  | 'letterboxdImported';

/** Something the user did that modified the database. */
export interface ActivityLogEntry {
  id: string;
  type: ActivityType;
  /** When it happened (date and time, UTC). */
  occurredAt: string;
  /** The movie it was about. Null if it was not about one movie, or the movie was deleted since. */
  movieId: string | null;
  /** The movie's title when it happened. Null if it was not about one movie. */
  movieTitle: string | null;
  /** What exactly happened, in a few words (e.g. the rating or the note). */
  detail: string | null;
}

export interface PageQuery {
  page?: number;
  pageSize?: number;
}

/** `any`: at least one of the genres, `all`: every one of them. */
export type GenreMatch = 'any' | 'all';

/** How several tags of a filter are combined. */
export type TagMatch = 'any' | 'all';

export interface WatchlistQuery extends PageQuery {
  /** Only movies with these genres; all movies if empty. */
  genreIds?: number[];
  /** How `genreIds` are combined. Default: `any`. */
  genreMatch?: GenreMatch;
  /** Only movies released on or after this day ("YYYY-MM-DD"); movies without release date are left out. */
  releasedFrom?: string;
  /** Only movies released on or before this day ("YYYY-MM-DD"); movies without release date are left out. */
  releasedTo?: string;
  /** Only movies put on the watchlist on or after this day ("YYYY-MM-DD", UTC). */
  addedFrom?: string;
  /** Only movies put on the watchlist on or before this day ("YYYY-MM-DD", UTC). */
  addedTo?: string;
  /** Only movies that are at least this many minutes long; movies without runtime are left out. */
  runtimeFrom?: number;
  /** Only movies that are at most this many minutes long; movies without runtime are left out. */
  runtimeTo?: number;
  /** Only movies whose title or original title contains this text. */
  search?: string;
  /** Only items with these tags (case does not matter), see `tagMatch`. */
  tag?: string[];
  /** How the tags are combined. Default: `any`. */
  tagMatch?: TagMatch;
  /** Only movies that are in the diary already. */
  watched?: boolean;
}

export interface User {
  id: string;
  email: string;
  name: string;
  pictureUrl: string | null;
}

export type ImportStatus = 'running' | 'completed' | 'failed';

/** A film as Letterboxd names it. */
export interface ImportFilm {
  name: string;
  year: number | null;
}

export interface ImportResult {
  diaryEntriesImported: number;
  /** Viewings that were in the diary already (same movie, same day). */
  diaryEntriesSkipped: number;
  watchlistItemsImported: number;
  /** Films that were on the watchlist already. */
  watchlistItemsSkipped: number;
  /** Films TMDB does not know (or the server has no TMDB access): added as manual movies. */
  manualMovies: ImportFilm[];
  /** Films that could not be looked up because TMDB failed. Not imported; importing again retries them. */
  failedFilms: ImportFilm[];
  /** Rows of the export that were skipped, and why. */
  warnings: string[];
}

export interface ImportJob {
  id: string;
  status: ImportStatus;
  /** The number of different films in the diary and the watchlist; 0 until the import has started. */
  filmsTotal: number;
  filmsProcessed: number;
  result: ImportResult | null;
  error: string | null;
}

/** The whole diary in numbers, over its whole time, whatever the filters are. */
export interface ViewingTotals {
  /** Logged viewings, rewatches included. */
  viewings: number;
  /** Distinct movies among them: a movie watched three times counts once. */
  movies: number;
  rewatches: number;
  liked: number;
  /** Viewings that were written about. */
  reviews: number;
  /** The runtime of the watched movies, added up, over `viewingsWithKnownRuntime` only. */
  runtimeMinutes: number;
  /** How many viewings `runtimeMinutes` is made of: a movie without a runtime cannot contribute. */
  viewingsWithKnownRuntime: number;
  /** In half stars, over `ratedViewings` only. Null while nothing is rated. */
  averageRating: number | null;
  ratedViewings: number;
  /** The most days in a row with at least one viewing, ever. */
  longestStreakDays: number;
  /** The days in a row reaching up to today; yesterday still counts. */
  currentStreakDays: number;
  firstViewingOn: string | null;
  lastViewingOn: string | null;
}

export interface MonthlyViewings {
  /** Null if the viewings are those of this month in all years. */
  year: number | null;
  /** From 1 (January) to 12 (December). */
  month: number;
  viewings: number;
}

/** This year, a year ("2025"), or the whole diary. */
export type StatisticsPeriod = 'thisYear' | 'allTime' | `${number}`;

export interface StatisticsQuery {
  /** Default: `thisYear`. */
  period?: StatisticsPeriod;
  /** Only viewings with these tags (case does not matter), see `tagMatch`. */
  tag?: string[];
  /** How the tags are combined. Default: `any`. */
  tagMatch?: TagMatch;
}

export interface WeekdayViewings {
  /** From 1 (Monday) to 7 (Sunday), as in ISO 8601. */
  weekday: number;
  viewings: number;
}

export interface RatingCount {
  /** In half stars: 1 is half a star, 10 is five stars. */
  rating: number;
  viewings: number;
}

/** @param averageRating In half stars, over the rated viewings of this genre. Null while none is rated. */
export interface GenreStatistics {
  name: string;
  viewings: number;
  averageRating: number | null;
}

/** @param averageRating In half stars, over the rated viewings with this tag. Null while none is rated. */
export interface TagStatistics {
  /** In the normalized form it is stored in. */
  tag: string;
  viewings: number;
  averageRating: number | null;
}

export interface DecadeViewings {
  /** Its first year, so 1970 is the 1970s. */
  decade: number;
  viewings: number;
}

export interface RuntimeViewings {
  /** The shortest runtime of the band, included. */
  fromMinutes: number;
  /** The runtime the next band starts at, excluded. Null in the last, open-ended band. */
  toMinutes: number | null;
  viewings: number;
}

/**
 * What the user's diary adds up to. The totals and all tags are those of the whole diary, everything
 * else those of the viewings that match the filters.
 */
export interface Statistics {
  totals: ViewingTotals;
  /** Every tag of the diary, most used first: what the viewings can be filtered by. */
  allTags: string[];
  /** The year that the period `thisYear` stands for. */
  thisYear: number;
  /** The twelve months of the period, January first, including the ones without a viewing. */
  viewingsPerMonth: MonthlyViewings[];
  /** The seven days of the week, Monday first, including the ones without a viewing. */
  viewingsPerWeekday: WeekdayViewings[];
  /** How often each rating was given, from half a star to five, lowest first. */
  ratings: RatingCount[];
  /** Most watched first. A viewing counts for each genre of its movie. */
  genres: GenreStatistics[];
  /** Viewings of movies that have no genre, which `genres` cannot account for. */
  viewingsWithoutGenre: number;
  /** Oldest first, from the oldest watched decade to the newest, with the empty ones in between. */
  decades: DecadeViewings[];
  /** Viewings of movies that do not say when they came out, which `decades` cannot account for. */
  viewingsWithoutReleaseDate: number;
  /** How long the watched movies are, in fixed bands, shortest first. Only those with a known runtime. */
  runtimes: RuntimeViewings[];
  /** Viewings of movies that do not say how long they are, which `runtimes` cannot account for. */
  viewingsWithoutRuntime: number;
  /** The tags of the viewings, most used first. */
  tags: TagStatistics[];
}
