import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { Statistics as StatisticsData } from '../../core/api/models';
import { Statistics } from './statistics';

const monthsOf = (year: number | null, ...viewings: number[]): StatisticsData['viewingsPerMonth'] =>
  viewings.map((count, index) => ({ year, month: index + 1, viewings: count }));
const months = (...viewings: number[]) => monthsOf(2026, ...viewings);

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
  allTags: ['cinema', 'home'],
  thisYear: 2026,
  viewingsPerMonth: months(1, 0, 3, 2, 0, 0, 1, 1, 0, 2, 2, 0),
  viewingsPerWeekday: [1, 0, 1, 0, 3, 5, 2].map((viewings, index) => ({
    weekday: index + 1,
    viewings,
  })),
  ratings: ratings({ 7: 6, 8: 4, 10: 2 }),
  genres: [
    { name: 'Horror', viewings: 7, averageRating: 8 },
    { name: 'Comedy', viewings: 3, averageRating: null },
  ],
  viewingsWithoutGenre: 0,
  decades: [
    { decade: 1970, viewings: 1 },
    { decade: 1980, viewings: 0 },
    { decade: 1990, viewings: 4 },
  ],
  viewingsWithoutReleaseDate: 0,
  runtimes: [
    { fromMinutes: 0, toMinutes: 90, viewings: 2 },
    { fromMinutes: 90, toMinutes: 120, viewings: 5 },
    { fromMinutes: 120, toMinutes: 150, viewings: 0 },
    { fromMinutes: 150, toMinutes: null, viewings: 1 },
  ],
  viewingsWithoutRuntime: 0,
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

  it('draws the weekdays from Monday to Sunday, scaled to the busiest one', async () => {
    await open();

    const weekdayBars = bars('weekdays');
    expect(weekdayBars.map((bar) => bar.value)).toEqual(['1', '0', '1', '0', '3', '5', '2']);
    expect(weekdayBars.every((bar) => bar.max === '5')).toBe(true);
    const labels = Array.from(find('weekdays')!.querySelectorAll('span:first-child'));
    expect(labels.map((label) => label.textContent)).toEqual([
      'Monday',
      'Tuesday',
      'Wednesday',
      'Thursday',
      'Friday',
      'Saturday',
      'Sunday',
    ]);
  });

  const period = () => page().querySelector<HTMLSelectElement>('#period')!;
  const tagButton = (label: string) =>
    Array.from(page().querySelectorAll<HTMLButtonElement>('app-tag-filter button')).find(
      (button) => button.textContent!.trim() === label,
    )!;
  const url = () => TestBed.inject(Router).url;
  async function answerMonths(query: string, ...viewings: number[]) {
    await harness.fixture.whenStable();
    http.expectOne('/api/statistics' + query).flush(
      statistics({
        allTags: ['cinema', 'horror'],
        viewingsPerMonth: months(...viewings),
      }),
    );
    await harness.fixture.whenStable();
    harness.detectChanges();
  }

  it('shows the statistics of a year or of all time', async () => {
    const totals = { ...statistics().totals, firstViewingOn: '2024-05-01' };
    await open(statistics({ totals }));
    expect(Array.from(period().options).map((option) => option.text.trim())).toEqual([
      'This year',
      'All time',
      '2025',
      '2024',
    ]);

    period().value = '2025';
    period().dispatchEvent(new Event('change'));
    await answerMonths('?period=2025', 4, 2);
    expect(url()).toBe('/statistics?period=2025');
    expect(bars('months')).toEqual([
      { value: '4', max: '4' },
      { value: '2', max: '4' },
    ]);

    period().value = 'allTime';
    period().dispatchEvent(new Event('change'));
    await harness.fixture.whenStable();
    http
      .expectOne('/api/statistics?period=allTime')
      .flush(statistics({ totals, viewingsPerMonth: monthsOf(null, 5) }));
    await harness.fixture.whenStable();
    harness.detectChanges();
    expect(bars('months')).toEqual([{ value: '5', max: '5' }]);
    // The month of all years, so it says none.
    expect(find('months')!.querySelector('span')!.textContent).toBe('January');

    period().value = '';
    period().dispatchEvent(new Event('change'));
    await answerMonths('', 1, 2);
    expect(url()).toBe('/statistics');
    expect(bars('months').length).toBe(2);
  });

  it('counts the viewings with any or all of several tags', async () => {
    await open(
      statistics({
        allTags: ['cinema', 'horror'],
      }),
    );

    tagButton('horror').click();
    await answerMonths('?tag=horror', 2);
    tagButton('cinema').click();
    await answerMonths('?tag=cinema&tag=horror', 3);
    expect(tagButton('cinema').getAttribute('aria-pressed')).toBe('true');
    tagButton('All of them').click();
    await answerMonths('?tag=cinema&tag=horror&tagMatch=all', 1);

    expect(bars('months')).toEqual([{ value: '1', max: '1' }]);
    expect(url()).toBe('/statistics?tag=cinema&tag=horror&tagMatch=all');
    // The totals are those of the whole diary.
    expect(find('viewings')!.textContent).toContain('12');
  });

  it('takes the filters from the URL', async () => {
    await harness.navigateByUrl('/statistics?period=2019&tag=cinema', Statistics);
    await answerMonths('?period=2019&tag=cinema', 7);

    expect(period().value).toBe('2019');
    expect(tagButton('cinema').getAttribute('aria-pressed')).toBe('true');
    expect(bars('months')).toEqual([{ value: '7', max: '7' }]);
  });

  it('ignores a period it does not know', async () => {
    await harness.navigateByUrl('/statistics?period=forever', Statistics);
    http.expectOne('/api/statistics').flush(statistics());
    await harness.fixture.whenStable();

    expect(period().value).toBe('');
    expect(bars('months').length).toBe(12);
  });

  it('applies the filters to every view, but not to the totals', async () => {
    await open();

    tagButton('home').click();
    await harness.fixture.whenStable();
    http.expectOne('/api/statistics?tag=home').flush(
      statistics({
        ratings: ratings(),
        genres: [],
        viewingsWithoutGenre: 2,
        decades: [],
        runtimes: [{ fromMinutes: 0, toMinutes: 90, viewings: 1 }],
        viewingsWithoutRuntime: 1,
        tags: [{ tag: 'home', viewings: 2, averageRating: null }],
      }),
    );
    await harness.fixture.whenStable();

    expect(find('viewings')!.textContent).toContain('12');
    expect(find('ratings')!.textContent).toContain('No rated viewings.');
    expect(bars('genres')).toEqual([]);
    expect(find('decades')!.textContent).toContain('Nothing to show.');
    expect(find('without-runtime')!.textContent!.replace(/\s+/g, ' ')).toContain('Over 1 of 2');
    expect(find('tags')!.textContent).toContain('home');
    // The other tags can still be selected, although nothing that is shown has them.
    expect(tagButton('cinema')).toBeTruthy();
    // The links list what is left out of what is shown.
    expect(find('without-genre')!.querySelector('a')!.getAttribute('href')).toBe(
      '/diary?missing=genre&from=2026-01-01&to=2026-12-31&tag=home',
    );
  });

  it('links to the diary without a period for all time', async () => {
    await harness.navigateByUrl('/statistics?period=allTime', Statistics);
    http
      .expectOne('/api/statistics?period=allTime')
      .flush(statistics({ viewingsPerMonth: monthsOf(null, 5), viewingsWithoutGenre: 1 }));
    await harness.fixture.whenStable();

    expect(find('without-genre')!.querySelector('a')!.getAttribute('href')).toBe(
      '/diary?missing=genre',
    );
  });

  it('keeps the totals and the filters when the filtered statistics cannot be loaded', async () => {
    await open();

    tagButton('cinema').click();
    await harness.fixture.whenStable();
    http
      .expectOne('/api/statistics?tag=cinema')
      .flush({ title: 'Server error' }, { status: 500, statusText: 'Server Error' });
    await harness.fixture.whenStable();

    expect(page().querySelector('.notification.is-danger')).not.toBeNull();
    expect(find('viewings')).not.toBeNull();
    // These would be the ones of the previous filters.
    expect(find('views')).toBeNull();

    tagButton('cinema').click();
    await answerMonths('', 1);
    expect(page().querySelector('.notification.is-danger')).toBeNull();
    expect(find('views')).not.toBeNull();
  });

  it('has the filters above the views, each of which can be collapsed', async () => {
    await open();

    const views = Array.from(page().querySelectorAll('details'));
    expect(views.map((view) => view.querySelector('summary')!.textContent!.trim())).toEqual([
      'Viewings per month',
      'Viewings per weekday',
      'Ratings',
      'Genres',
      'Decades',
      'Runtimes',
      'Tags',
    ]);
    expect(views.every((view) => view.open)).toBe(true);
    const position = find('filters')!.compareDocumentPosition(views[0]);
    expect(position & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });

  it('keeps a view collapsed when the filters change', async () => {
    await open();
    const ratings = () => find('ratings')!.closest('details')!;

    ratings().open = false;
    tagButton('cinema').click();
    await answerMonths('?tag=cinema', 1);

    expect(ratings().open).toBe(false);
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

  /** "tag 1" is the most used one. */
  const manyTags = (count: number): StatisticsData['tags'] =>
    Array.from({ length: count }, (_, index) => ({
      tag: `tag ${index + 1}`,
      viewings: count - index,
      averageRating: null,
    }));

  it('shows the ten most used tags, and all of them on request', async () => {
    await open(statistics({ tags: manyTags(12) }));
    const button = () => find('tags')!.querySelector('button')!;

    expect(bars('tags').length).toBe(10);
    expect(find('tags')!.textContent).not.toContain('tag 12');
    expect(button().textContent!.trim()).toBe('Show all 12 tags');
    expect(button().getAttribute('aria-expanded')).toBe('false');

    button().click();
    await harness.fixture.whenStable();
    expect(bars('tags').length).toBe(12);
    expect(bars('tags')[11]).toEqual({ value: '1', max: '12' });
    expect(button().getAttribute('aria-expanded')).toBe('true');

    expect(button().textContent!.trim()).toBe('Show top 10');
    button().click();
    await harness.fixture.whenStable();
    expect(bars('tags').length).toBe(10);
  });

  it('has no button when every tag is shown already', async () => {
    await open(statistics({ tags: manyTags(10) }));

    expect(bars('tags').length).toBe(10);
    expect(find('tags')!.querySelector('button')).toBeNull();
  });

  it('names the decades and the runtime bands, scaled to the busiest one', async () => {
    await open();

    expect(find('decades')!.textContent).toContain('1970s');
    expect(bars('decades')).toEqual([
      { value: '1', max: '4' },
      { value: '0', max: '4' },
      { value: '4', max: '4' },
    ]);
    // The band labels are read off the bounds the API describes them with.
    const runtimes = find('runtimes')!.textContent!.replace(/\s+/g, ' ');
    expect(runtimes).toContain('Under 90 min');
    expect(runtimes).toContain('90–120 min');
    expect(runtimes).toContain('150 min and up');
  });

  it('says what the decades and the runtime bands leave out', async () => {
    await open(
      statistics({
        viewingsWithoutReleaseDate: 2,
        viewingsWithoutRuntime: 4,
      }),
    );

    expect(find('without-release-date')!.textContent).toContain(
      '2 viewings of movies that do not say when they came out',
    );
    expect(find('without-runtime')!.textContent!.replace(/\s+/g, ' ')).toContain(
      'Over 8 of 12 viewings',
    );
  });

  it('counts movies without a genre instead of dropping them', async () => {
    await open(statistics({ viewingsWithoutGenre: 3 }));

    expect(find('without-genre')!.textContent).toContain('3 viewings of movies without a genre');
  });

  it('links each footnote to the diary entries it leaves out', async () => {
    // "1 viewings of movies that do not say when they came out" should answer *which*.
    await open(
      statistics({
        viewingsWithoutGenre: 3,
        viewingsWithoutReleaseDate: 2,
        viewingsWithoutRuntime: 4,
      }),
    );

    expect(find('without-genre')!.querySelector('a')!.getAttribute('href')).toBe(
      '/diary?missing=genre&from=2026-01-01&to=2026-12-31',
    );
    expect(find('without-release-date')!.querySelector('a')!.getAttribute('href')).toBe(
      '/diary?missing=releaseDate&from=2026-01-01&to=2026-12-31',
    );
    expect(find('without-runtime')!.querySelector('a')!.getAttribute('href')).toBe(
      '/diary?missing=runtime&from=2026-01-01&to=2026-12-31',
    );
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
