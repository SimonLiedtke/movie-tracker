import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { SharedDiary } from './shared-diary';

const TOKEN = 'ABCDEFGHJKMNPQRSTVWXYZ0123456789';

function entry(id: string, watchedOn: string, overrides: Record<string, unknown> = {}) {
  return {
    id,
    movie: { id: `movie-${id}`, title: 'Alien', releaseDate: '1979-05-25', posterUrl: null },
    watchedOn,
    rating: 9,
    review: null,
    isRewatch: false,
    liked: false,
    tags: [],
    ...overrides,
  };
}

describe('Shared diary', () => {
  let http: HttpTestingController;
  let harness: RouterTestingHarness;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: 'shared/diary/:token', component: SharedDiary }]),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    harness = await RouterTestingHarness.create();
  });

  afterEach(() => http.verify());

  const page = () => harness.routeNativeElement as HTMLElement;
  const rows = () => Array.from(page().querySelectorAll('tbody tr'));

  async function open(token: string, body: object, query = '', status = 200): Promise<void> {
    await harness.navigateByUrl(`/shared/diary/${token}${query}`, SharedDiary);
    const request = http.expectOne(
      `/api/shared-diaries/${token}?page=${new URLSearchParams(query.slice(1)).get('page') ?? 1}&pageSize=25`,
    );
    if (status === 200) {
      request.flush(body);
    } else {
      request.flush(body, { status, statusText: 'Not Found' });
    }
    await harness.fixture.whenStable();
  }

  it('shows the owner and their viewings, grouped by month', async () => {
    await open(TOKEN, {
      ownerName: 'Alice',
      entries: {
        items: [
          entry('1', '2026-10-31', { liked: true, tags: ['cinema'], review: 'Still terrifying.' }),
          entry('2', '2026-09-30', { isRewatch: true }),
        ],
        page: 1,
        pageSize: 25,
        totalCount: 2,
      },
    });

    expect(page().querySelector('.title')?.textContent).toContain('Alice');
    expect(page().textContent).toContain('2 viewings');
    expect(page().querySelectorAll('tbody').length).toBe(2);
    const months = Array.from(page().querySelectorAll('tbody th')).map((th) =>
      th.textContent?.trim(),
    );
    expect(months).toEqual(['October 2026', 'September 2026']);
    expect(page().textContent).toContain('Still terrifying.');
    expect(page().textContent).toContain('cinema');
  });

  it('offers nothing to click into the owner s account', async () => {
    await open(TOKEN, {
      ownerName: 'Alice',
      entries: { items: [entry('1', '2026-10-31')], page: 1, pageSize: 25, totalCount: 1 },
    });

    // A visitor has no session, so there is nothing for them on the movie or edit pages.
    expect(rows().flatMap((row) => Array.from(row.querySelectorAll('a')))).toEqual([]);
    expect(page().querySelectorAll('button.delete').length).toBe(0);
  });

  it('says that an unknown or switched-off link does not work', async () => {
    await open(TOKEN, { title: 'Not Found' }, '', 404);

    expect(page().textContent).toContain('This link does not work');
    expect(page().querySelector('table')).toBeNull();
  });

  it('shows an empty diary without pretending the link is broken', async () => {
    await open(TOKEN, {
      ownerName: 'Alice',
      entries: { items: [], page: 1, pageSize: 25, totalCount: 0 },
    });

    expect(page().textContent).toContain('This diary has no entries yet');
    expect(page().textContent).not.toContain('This link does not work');
  });

  it('pages through a long diary', async () => {
    await open(TOKEN, {
      ownerName: 'Alice',
      entries: { items: [entry('1', '2026-10-31')], page: 1, pageSize: 25, totalCount: 30 },
    });

    const next = page().querySelector<HTMLButtonElement>('.pagination-next')!;
    next.click();
    await harness.fixture.whenStable();
    http.expectOne(`/api/shared-diaries/${TOKEN}?page=2&pageSize=25`).flush({
      ownerName: 'Alice',
      entries: { items: [entry('2', '2026-09-30')], page: 2, pageSize: 25, totalCount: 30 },
    });
    await harness.fixture.whenStable();

    expect(TestBed.inject(Router).url).toBe(`/shared/diary/${TOKEN}?page=2`);
  });

  it('asks for the poster the share serves, not the owner s private one', async () => {
    const posterUrl = `/api/shared-diaries/${TOKEN}/movies/movie-1/poster`;
    await open(TOKEN, {
      ownerName: 'Alice',
      entries: {
        items: [
          entry('1', '2026-10-31', {
            movie: { id: 'movie-1', title: 'Home Video', releaseDate: null, posterUrl },
          }),
        ],
        page: 1,
        pageSize: 25,
        totalCount: 1,
      },
    });

    expect(page().querySelector('img')?.getAttribute('src')).toBe(posterUrl);
  });
});
