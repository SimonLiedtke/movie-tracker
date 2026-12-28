import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { Statistics as StatisticsData } from '../../core/api/models';
import { Statistics } from './statistics';

const months = (...viewings: number[]): StatisticsData['viewingsPerMonth'] =>
  viewings.map((count, index) => ({
    month: `2026-${String(index + 1).padStart(2, '0')}-01`,
    viewings: count,
  }));

/** Every rating from half a star to five, so the chart always has its ten bars. */
const ratings = (given: Record<number, number> = {}): StatisticsData['ratings'] =>
  Array.from({ length: 10 }, (_, index) => ({
    rating: index + 1,
    viewings: given[index + 1] ?? 0,
  }));

const statistics = (changes: Partial<StatisticsData> = {}): StatisticsData => ({
  totals: {
    viewings: 12,
    movies: 10,
    rewatches: 2,
    liked: 5,
    reviews: 3,
    runtimeMinutes: 1380,
    viewingsWithKnownRuntime: 12,
    averageRating: 7,
    ratedViewings: 12,
    longestStreakDays: 4,
    currentStreakDays: 2,
    firstViewingOn: '2026-01-04',
    lastViewingOn: '2026-11-12',
    ...changes.totals,
  },
  viewingsPerMonth: months(1, 0, 3, 2, 0, 0, 1, 1, 0, 2, 2, 0),
  ratings: ratings({ 7: 6, 8: 4, 10: 2 }),
  genres: [
    { name: 'Horror', viewings: 7, averageRating: 8 },
    { name: 'Comedy', viewings: 3, averageRating: null },
  ],
  viewingsWithoutGenre: 0,
  tags: [{ tag: 'cinema', viewings: 4, averageRating: 9 }],
  ...changes,
});

describe('Statistics', () => {
  let http: HttpTestingController;
  let harness: RouterTestingHarness;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: 'statistics', component: Statistics }]),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    harness = await RouterTestingHarness.create();
  });

  afterEach(() => http.verify());

  const page = () => harness.routeNativeElement as HTMLElement;
  const text = () => page().textContent!.replace(/\s+/g, ' ');
  const find = (test: string) => page().querySelector(`[data-test="${test}"]`);
  const bars = (test: string) =>
    Array.from(find(test)!.querySelectorAll('progress')).map((bar) => ({
      value: bar.getAttribute('value'),
      max: bar.getAttribute('max'),
    }));

  async function open(response: StatisticsData | 'error' = statistics()) {
    await harness.navigateByUrl('/statistics', Statistics);
    const request = http.expectOne('/api/statistics');
    if (response === 'error') {
      request.flush({ title: 'Server error' }, { status: 500, statusText: 'Server Error' });
    } else {
      request.flush(response);
    }
    await harness.fixture.whenStable();
    harness.detectChanges();
  }

  it('shows a progress bar until the statistics are loaded', async () => {
    await harness.navigateByUrl('/statistics', Statistics);
    expect(page().querySelector('progress')).not.toBeNull();

    http.expectOne('/api/statistics').flush(statistics());
    await harness.fixture.whenStable();
    harness.detectChanges();

    expect(find('viewings')!.textContent).toContain('12');
  });

  it('shows the totals, with the hours in whole hours and the rating in stars', async () => {
    await open();

    expect(find('viewings')!.textContent).toContain('12');
    expect(find('hours')!.textContent).toContain('23');
    // The API counts in half stars, the page shows stars.
    expect(find('average')!.textContent).toContain('3.5');
    expect(find('streak')!.textContent).toContain('2');
    expect(text()).toContain('2 rewatches');
    expect(text()).toContain('longest streak 4 days');
  });

  it('says what a number is based on when it cannot cover every viewing', async () => {
    await open(
      statistics({
        totals: { ...statistics().totals, ratedViewings: 8, viewingsWithKnownRuntime: 9 },
      }),
    );

    expect(find('footnotes')!.textContent).toContain('average over 8 rated');
    expect(find('footnotes')!.textContent).toContain('hours over 9 of 12 viewings');
  });

  it('draws every month and every rating, scaled to the busiest one', async () => {
    await open();

    const monthBars = bars('months');
    expect(monthBars.length).toBe(12);
    // Scaled against the busiest month, so the tallest bar fills its track.
    expect(monthBars[2]).toEqual({ value: '3', max: '3' });
    expect(monthBars[1]).toEqual({ value: '0', max: '3' });
    expect(bars('ratings').length).toBe(10);
    expect(text()).toContain('March 2026');
  });

  it('shows genres and tags with their own average rating', async () => {
    await open();

    expect(find('genres')!.textContent).toContain('Horror');
    expect(find('genres')!.textContent).toContain('7 · 4.0');
    // A genre nothing was rated in shows no average rather than a zero.
    expect(find('genres')!.textContent).toContain('3 · –');
    expect(find('tags')!.textContent).toContain('cinema');
    expect(find('tags')!.textContent).toContain('4 · 4.5');
  });

  it('counts movies without a genre instead of dropping them', async () => {
    await open(statistics({ viewingsWithoutGenre: 3 }));

    expect(find('without-genre')!.textContent).toContain('3 viewings of movies without a genre');
  });

  it('invites the user to log something when the diary is empty', async () => {
    await open(
      statistics({
        totals: {
          viewings: 0,
          movies: 0,
          rewatches: 0,
          liked: 0,
          reviews: 0,
          runtimeMinutes: 0,
          viewingsWithKnownRuntime: 0,
          averageRating: null,
          ratedViewings: 0,
          longestStreakDays: 0,
          currentStreakDays: 0,
          firstViewingOn: null,
          lastViewingOn: null,
        },
      }),
    );

    expect(text()).toContain('Log a viewing and this page fills up');
    expect(find('months')).toBeNull();
  });

  it('reports a failure instead of showing an empty page', async () => {
    await open('error');

    expect(page().querySelector('.notification.is-danger')).not.toBeNull();
    expect(find('viewings')).toBeNull();
  });
});
