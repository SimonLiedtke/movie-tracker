import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { MovieList } from './movie-list';

const EMPTY = { items: [], page: 1, pageSize: 24, totalCount: 0 };

describe('Movie list filters', () => {
  let http: HttpTestingController;
  let harness: RouterTestingHarness;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: 'movies', component: MovieList }]),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    harness = await RouterTestingHarness.create();
  });

  afterEach(() => http.verify());

  const page = () => harness.routeNativeElement as HTMLElement;
  const select = (id: string) => page().querySelector<HTMLSelectElement>(`#${id}`)!;
  const input = (id: string) => page().querySelector<HTMLInputElement>(`#${id}`)!;
  const disabled = (id: string) =>
    Array.from(select(id).options)
      .filter((option) => option.disabled)
      .map((option) => option.value);
  const url = () => TestBed.inject(Router).url;

  /** `filter` is the start of the query string, e.g. `ratingFrom=7&`. */
  async function answer(filter: string) {
    http.expectOne(`/api/movies?${filter}sort=title&page=1&pageSize=24`).flush(EMPTY);
    await harness.fixture.whenStable();
  }

  /** What the filters offer. */
  function answerChoices() {
    http.expectOne('/api/genres').flush([]);
    http.expectOne('/api/diary-entries/tags').flush(['cinema', 'horror']);
    http.expectOne('/api/watchlist/tags').flush(['cinema', 'weekend']);
  }

  async function open(target: string, filter: string) {
    await harness.navigateByUrl(target, MovieList);
    answerChoices();
    await answer(filter);
  }

  async function choose(id: string, value: string) {
    const field = page().querySelector<HTMLInputElement | HTMLSelectElement>(`#${id}`)!;
    field.value = value;
    field.dispatchEvent(new Event('change'));
    await harness.fixture.whenStable();
  }

  it('shows the rating range of the URL, which cannot be reversed', async () => {
    await open('/movies?ratingFrom=4&ratingTo=8', 'ratingFrom=4&ratingTo=8&');

    expect(select('ratingFrom').value).toBe('4');
    expect(select('ratingTo').value).toBe('8');
    expect(disabled('ratingFrom')).toEqual(['9', '10']);
    expect(disabled('ratingTo')).toEqual(['1', '2', '3']);
  });

  it('filters by the chosen rating range, starting again at the first page', async () => {
    await harness.navigateByUrl('/movies?page=2', MovieList);
    answerChoices();
    http.expectOne('/api/movies?sort=title&page=2&pageSize=24').flush({ ...EMPTY, page: 2 });
    await harness.fixture.whenStable();

    await choose('ratingFrom', '7');
    expect(url()).toBe('/movies?ratingFrom=7');
    await answer('ratingFrom=7&');

    await choose('ratingTo', '9');
    expect(url()).toBe('/movies?ratingFrom=7&ratingTo=9');
    await answer('ratingFrom=7&ratingTo=9&');

    await choose('ratingFrom', '');
    expect(url()).toBe('/movies?ratingTo=9');
    await answer('ratingTo=9&');
  });

  it('filters by watched or unwatched movies', async () => {
    await open('/movies?watched=maybe', '');
    expect(select('watched').value).toBe('');
    expect(Array.from(select('watched').options).map((option) => option.text)).toEqual([
      'All',
      'Watched Only',
      'Unwatched Only',
    ]);

    await choose('watched', 'true');
    expect(url()).toBe('/movies?watched=true');
    await answer('watched=true&');

    await choose('watched', '');
    expect(url()).toBe('/movies');
    await answer('');
  });

  it('shows the unwatched filter of the URL, which can be cleared', async () => {
    await open('/movies?watched=false', 'watched=false&');

    expect(select('watched').value).toBe('false');
    expect(page().querySelector('.notification button')).not.toBeNull(); // Clears the filters.
  });

  it('filters by the chosen range of release years', async () => {
    await open('/movies?yearFrom=1970', 'yearFrom=1970&');
    expect(input('yearFrom').value).toBe('1970');
    expect(input('yearTo').min).toBe('1970');

    await choose('yearTo', '1979');
    expect(url()).toBe('/movies?yearFrom=1970&yearTo=1979');
    await answer('yearFrom=1970&yearTo=1979&');
    expect(input('yearFrom').max).toBe('1979');
    expect(page().querySelector('.notification button')).not.toBeNull(); // Clears the filters.

    await choose('yearFrom', '');
    expect(url()).toBe('/movies?yearTo=1979');
    await answer('yearTo=1979&');
  });

  it('filters by any or all tags of the diary and the watchlist', async () => {
    await open('/movies', '');
    const buttons = (group: string) =>
      Array.from(page().querySelectorAll<HTMLButtonElement>(`[aria-labelledby=${group}] button`));
    const click = async (group: string, label: string) => {
      buttons(group)
        .find((button) => button.textContent!.trim() === label)!
        .click();
      await harness.fixture.whenStable();
    };
    expect(buttons('tag-filter-label').map((button) => button.textContent!.trim())).toEqual([
      'cinema',
      'horror',
      'weekend',
    ]);

    await click('tag-filter-label', 'weekend');
    await answer('tag=weekend&');
    await click('tag-filter-label', 'horror');
    expect(url()).toBe('/movies?tag=horror&tag=weekend');
    await answer('tag=horror&tag=weekend&');

    await click('tag-match-label', 'All of them');
    expect(url()).toBe('/movies?tag=horror&tag=weekend&tagMatch=all');
    http
      .expectOne('/api/movies?tag=horror&tag=weekend&sort=title&page=1&pageSize=24&tagMatch=all')
      .flush(EMPTY);
    await harness.fixture.whenStable();
    expect(page().querySelector('.notification button')).not.toBeNull(); // Clears the filters.
  });

  it('shows the tags on the cards, with those of the filter highlighted', async () => {
    const movie = {
      id: 'm1',
      title: 'Alien',
      releaseDate: null,
      posterUrl: null,
      genres: [],
      latestRating: null,
      watchCount: 0,
      onWatchlist: false,
      tags: ['cinema', 'date night'],
    };
    await harness.navigateByUrl('/movies?tag=date%20night', MovieList);
    answerChoices();
    http
      .expectOne('/api/movies?tag=date%20night&sort=title&page=1&pageSize=24')
      .flush({ ...EMPTY, items: [movie, { ...movie, id: 'm2', tags: [] }], totalCount: 2 });
    await harness.fixture.whenStable();

    const cards = page().querySelectorAll('a.card');
    const texts = (selector: string) =>
      Array.from(cards[0].querySelectorAll(selector)).map((tag) => tag.textContent!.trim());
    expect(texts('.card-tags .tag')).toEqual(['cinema', 'date night']);
    expect(texts('.card-tags .is-info')).toEqual(['date night']);
    expect(cards[1].querySelector('.card-tags')).toBeNull();
  });

  it('offers the tags that could be loaded', async () => {
    await harness.navigateByUrl('/movies', MovieList);
    http.expectOne('/api/genres').flush([]);
    http.expectOne('/api/diary-entries/tags').error(new ProgressEvent('error'));
    http.expectOne('/api/watchlist/tags').flush(['weekend']);
    await answer('');

    const tags = page().querySelectorAll('[aria-labelledby=tag-filter-label] button');
    expect(Array.from(tags).map((tag) => tag.textContent!.trim())).toEqual(['weekend']);
  });

  it('can be cleared when nothing matches', async () => {
    await open('/movies?ratingFrom=9', 'ratingFrom=9&');

    page().querySelector<HTMLButtonElement>('.notification button')!.click();
    await harness.fixture.whenStable();

    expect(url()).toBe('/movies');
    await answer('');
  });
});
