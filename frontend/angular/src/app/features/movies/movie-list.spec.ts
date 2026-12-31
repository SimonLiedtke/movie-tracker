import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { MovieList } from './movie-list';

const EMPTY = { items: [], page: 1, pageSize: 24, totalCount: 0 };

describe('Movie list rating filter', () => {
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

  async function open(target: string, filter: string) {
    await harness.navigateByUrl(target, MovieList);
    http.expectOne('/api/genres').flush([]);
    await answer(filter);
  }

  async function choose(id: string, value: string) {
    select(id).value = value;
    select(id).dispatchEvent(new Event('change'));
    await harness.fixture.whenStable();
  }

  it('shows the range of the URL, which cannot be reversed', async () => {
    await open('/movies?ratingFrom=4&ratingTo=8', 'ratingFrom=4&ratingTo=8&');

    expect(select('ratingFrom').value).toBe('4');
    expect(select('ratingTo').value).toBe('8');
    expect(disabled('ratingFrom')).toEqual(['9', '10']);
    expect(disabled('ratingTo')).toEqual(['1', '2', '3']);
  });

  it('filters by the chosen range, starting again at the first page', async () => {
    await harness.navigateByUrl('/movies?page=2', MovieList);
    http.expectOne('/api/genres').flush([]);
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

  it('can be cleared when nothing matches', async () => {
    await open('/movies?ratingFrom=9', 'ratingFrom=9&');

    page().querySelector<HTMLButtonElement>('.notification button')!.click();
    await harness.fixture.whenStable();

    expect(url()).toBe('/movies');
    await answer('');
  });
});
