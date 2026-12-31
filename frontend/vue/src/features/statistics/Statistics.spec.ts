import { flushPromises, type VueWrapper } from '@vue/test-utils';
import { describe, expect, it } from 'vitest';
import { createApi } from '../../core/api/api';
import { createHttp } from '../../core/api/http';
import type { Statistics as StatisticsData } from '../../core/api/models';
import { statisticsProps } from '../../route-props';
import { useFakeBackend } from '../../test/fake-backend';
import { mountRoute } from '../../test/services';
import Statistics from './Statistics.vue';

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

const EMPTY: StatisticsData = statistics({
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
});

describe('Statistics', () => {
  const backend = useFakeBackend();

  const open = (url = '/statistics') =>
    mountRoute(
      url,
      { path: '/statistics', component: Statistics, props: statisticsProps },
      { api: createApi(createHttp()) },
    );

  async function openWith(response: StatisticsData): Promise<VueWrapper> {
    const { page } = await open();
    backend.expectOne('/api/statistics').flush(response);
    await flushPromises();
    return page;
  }

  const text = (page: VueWrapper) => page.text().replace(/\s+/g, ' ');
  const find = (page: VueWrapper, test: string) => page.get(`[data-test="${test}"]`);
  const bars = (page: VueWrapper, test: string) =>
    find(page, test)
      .findAll('progress')
      .map((bar) => ({ value: bar.attributes('value'), max: bar.attributes('max') }));

  it('shows a progress bar until the statistics are loaded', async () => {
    const { page } = await open();
    expect(page.find('progress').exists()).toBe(true);

    backend.expectOne('/api/statistics').flush(statistics());
    await flushPromises();

    expect(find(page, 'viewings').text()).toBe('12');
  });

  it('shows the totals, with the hours in whole hours and the rating in stars', async () => {
    const page = await openWith(statistics());

    expect(find(page, 'viewings').text()).toBe('12');
    expect(find(page, 'hours').text()).toBe('23');
    // The API counts in half stars, the page shows stars.
    expect(find(page, 'average').text()).toBe('3.5');
    expect(find(page, 'streak').text()).toBe('2');
    expect(text(page)).toContain('2 rewatches');
    expect(text(page)).toContain('longest streak 4 days');
  });

  it('says what a number is based on when it cannot cover every viewing', async () => {
    const page = await openWith(
      statistics({
        totals: { ...statistics().totals, ratedViewings: 8, viewingsWithKnownRuntime: 9 },
      }),
    );

    expect(text(page)).toContain('average over 8 rated');
    expect(text(page)).toContain('hours over 9 of 12 viewings');
  });

  it('draws every month and every rating, scaled to the busiest one', async () => {
    const page = await openWith(statistics());

    const monthBars = bars(page, 'months');
    expect(monthBars).toHaveLength(12);
    // Scaled against the busiest month, so the tallest bar fills its track.
    expect(monthBars[2]).toEqual({ value: '3', max: '3' });
    expect(monthBars[1]).toEqual({ value: '0', max: '3' });
    expect(bars(page, 'ratings')).toHaveLength(10);
    expect(text(page)).toContain('March 2026');
  });

  it('draws the weekdays from Monday to Sunday, scaled to the busiest one', async () => {
    const page = await openWith(statistics());

    const weekdayBars = bars(page, 'weekdays');
    expect(weekdayBars.map((bar) => bar.value)).toEqual(['1', '0', '1', '0', '3', '5', '2']);
    expect(weekdayBars.every((bar) => bar.max === '5')).toBe(true);
    const labels = find(page, 'weekdays').findAll('span:first-child');
    expect(labels.map((label) => label.text())).toEqual([
      'Monday',
      'Tuesday',
      'Wednesday',
      'Thursday',
      'Friday',
      'Saturday',
      'Sunday',
    ]);
  });

  const period = (page: VueWrapper) => page.get<HTMLSelectElement>('#period');
  const tagButton = (page: VueWrapper, label: string) =>
    page
      .findAll(
        '[aria-labelledby="tag-filter-label"] button, [aria-labelledby="tag-match-label"] button',
      )
      .find((button) => button.text() === label)!;
  async function answerMonths(query: string, ...viewings: number[]) {
    await flushPromises();
    backend.expectOne('/api/statistics' + query).flush(
      statistics({
        allTags: ['cinema', 'horror'],
        viewingsPerMonth: months(...viewings),
      }),
    );
    await flushPromises();
  }

  it('shows the statistics of a year or of all time', async () => {
    const { page, router } = await open();
    const totals = { ...statistics().totals, firstViewingOn: '2024-05-01' };
    backend.expectOne('/api/statistics').flush(statistics({ totals }));
    await flushPromises();
    expect(
      period(page)
        .findAll('option')
        .map((option) => option.text()),
    ).toEqual(['This year', 'All time', '2025', '2024']);

    await period(page).setValue('2025');
    await answerMonths('?period=2025', 4, 2);
    expect(router.currentRoute.value.fullPath).toBe('/statistics?period=2025');
    expect(bars(page, 'months')).toEqual([
      { value: '4', max: '4' },
      { value: '2', max: '4' },
    ]);

    await period(page).setValue('allTime');
    await flushPromises();
    backend
      .expectOne('/api/statistics?period=allTime')
      .flush(statistics({ totals, viewingsPerMonth: monthsOf(null, 5) }));
    await flushPromises();
    expect(bars(page, 'months')).toEqual([{ value: '5', max: '5' }]);
    // The month of all years, so it says none.
    expect(find(page, 'months').find('span').text()).toBe('January');

    await period(page).setValue('');
    await answerMonths('', 1, 2);
    expect(router.currentRoute.value.fullPath).toBe('/statistics');
    expect(bars(page, 'months').length).toBe(2);
  });

  it('counts the viewings with any or all of several tags', async () => {
    const { page, router } = await open();
    backend.expectOne('/api/statistics').flush(
      statistics({
        allTags: ['cinema', 'horror'],
      }),
    );
    await flushPromises();

    await tagButton(page, 'horror').trigger('click');
    await answerMonths('?tag=horror', 2);
    await tagButton(page, 'cinema').trigger('click');
    await answerMonths('?tag=cinema&tag=horror', 3);
    expect(tagButton(page, 'cinema').attributes('aria-pressed')).toBe('true');
    await tagButton(page, 'All of them').trigger('click');
    await answerMonths('?tag=cinema&tag=horror&tagMatch=all', 1);

    expect(bars(page, 'months')).toEqual([{ value: '1', max: '1' }]);
    expect(router.currentRoute.value.fullPath).toBe(
      '/statistics?tag=cinema&tag=horror&tagMatch=all',
    );
    // The totals are those of the whole diary.
    expect(find(page, 'viewings').text()).toBe('12');
  });

  it('takes the filters from the URL', async () => {
    const { page } = await open('/statistics?period=2019&tag=cinema');
    await answerMonths('?period=2019&tag=cinema', 7);

    expect(period(page).element.value).toBe('2019');
    expect(tagButton(page, 'cinema').attributes('aria-pressed')).toBe('true');
    expect(bars(page, 'months')).toEqual([{ value: '7', max: '7' }]);
  });

  it('ignores the answer to outdated filters', async () => {
    const totals = { ...statistics().totals, firstViewingOn: '2025-05-01' };
    const page = await openWith(statistics({ totals }));
    await period(page).setValue('2025');
    await flushPromises();
    const outdated = backend.expectOne('/api/statistics?period=2025');
    await period(page).setValue('allTime');
    await answerMonths('?period=allTime', 5);

    outdated.flush(statistics({ viewingsPerMonth: months(1, 1) }));
    await flushPromises();

    expect(bars(page, 'months')).toEqual([{ value: '5', max: '5' }]);
  });

  it('ignores a period it does not know', async () => {
    const { page } = await open('/statistics?period=forever');
    backend.expectOne('/api/statistics').flush(statistics());
    await flushPromises();

    expect(period(page).element.value).toBe('');
    expect(bars(page, 'months').length).toBe(12);
  });

  it('applies the filters to every view, but not to the totals', async () => {
    const page = await openWith(statistics());

    await tagButton(page, 'home').trigger('click');
    await flushPromises();
    backend.expectOne('/api/statistics?tag=home').flush(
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
    await flushPromises();

    expect(find(page, 'viewings').text()).toBe('12');
    expect(find(page, 'ratings').text()).toContain('No rated viewings.');
    expect(bars(page, 'genres')).toEqual([]);
    expect(find(page, 'decades').text()).toContain('Nothing to show.');
    expect(find(page, 'without-runtime').text().replace(/\s+/g, ' ')).toContain('Over 1 of 2');
    expect(find(page, 'tags').text()).toContain('home');
    // The other tags can still be selected, although nothing that is shown has them.
    expect(tagButton(page, 'cinema').exists()).toBe(true);
    // The links list what is left out of what is shown.
    expect(find(page, 'without-genre').get('a').attributes('href')).toBe(
      '/diary?missing=genre&from=2026-01-01&to=2026-12-31&tag=home',
    );
  });

  it('links to the diary without a period for all time', async () => {
    const { page } = await open('/statistics?period=allTime');
    backend
      .expectOne('/api/statistics?period=allTime')
      .flush(statistics({ viewingsPerMonth: monthsOf(null, 5), viewingsWithoutGenre: 1 }));
    await flushPromises();

    expect(find(page, 'without-genre').get('a').attributes('href')).toBe('/diary?missing=genre');
  });

  it('keeps the totals and the filters when the filtered statistics cannot be loaded', async () => {
    const page = await openWith(statistics());

    await tagButton(page, 'cinema').trigger('click');
    await flushPromises();
    backend
      .expectOne('/api/statistics?tag=cinema')
      .flush({ title: 'Server error' }, { status: 500, statusText: 'Server Error' });
    await flushPromises();

    expect(page.find('.notification.is-danger').exists()).toBe(true);
    expect(find(page, 'viewings').text()).toBe('12');
    // These would be the ones of the previous filters.
    expect(page.find('[data-test="views"]').exists()).toBe(false);

    await tagButton(page, 'cinema').trigger('click');
    await answerMonths('', 1);
    expect(page.find('.notification.is-danger').exists()).toBe(false);
    expect(page.find('[data-test="views"]').exists()).toBe(true);
  });

  it('has the filters above the views, each of which can be collapsed', async () => {
    const page = await openWith(statistics());

    const views = page.findAll('details');
    expect(views.map((view) => view.get('summary').text())).toEqual([
      'Viewings per month',
      'Viewings per weekday',
      'Ratings',
      'Genres',
      'Decades',
      'Runtimes',
      'Tags',
    ]);
    expect(views.every((view) => view.element.open)).toBe(true);
    const position = find(page, 'filters').element.compareDocumentPosition(views[0].element);
    expect(position & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });

  it('keeps a view collapsed when the filters change', async () => {
    const page = await openWith(statistics());
    const ratings = () => find(page, 'ratings').element.closest('details')!;

    ratings().open = false;
    await tagButton(page, 'cinema').trigger('click');
    await answerMonths('?tag=cinema', 1);

    expect(ratings().open).toBe(false);
  });

  it('shows genres and tags with their own average rating', async () => {
    const page = await openWith(statistics());

    expect(find(page, 'genres').text()).toContain('Horror');
    expect(find(page, 'genres').text()).toContain('7 · 4.0');
    // A genre nothing was rated in shows no average rather than a zero.
    expect(find(page, 'genres').text()).toContain('3 · –');
    expect(find(page, 'tags').text()).toContain('cinema');
    expect(find(page, 'tags').text()).toContain('4 · 4.5');
  });

  /** "tag 1" is the most used one. */
  const manyTags = (count: number): StatisticsData['tags'] =>
    Array.from({ length: count }, (_, index) => ({
      tag: `tag ${index + 1}`,
      viewings: count - index,
      averageRating: null,
    }));

  it('shows the ten most used tags, and all of them on request', async () => {
    const page = await openWith(statistics({ tags: manyTags(12) }));
    const button = find(page, 'tags').get('button');

    expect(bars(page, 'tags')).toHaveLength(10);
    expect(find(page, 'tags').text()).not.toContain('tag 12');
    expect(button.text()).toBe('Show all 12 tags');
    expect(button.attributes('aria-expanded')).toBe('false');

    await button.trigger('click');
    expect(bars(page, 'tags')).toHaveLength(12);
    expect(bars(page, 'tags')[11]).toEqual({ value: '1', max: '12' });
    expect(button.attributes('aria-expanded')).toBe('true');

    expect(button.text()).toBe('Show top 10');
    await button.trigger('click');
    expect(bars(page, 'tags')).toHaveLength(10);
  });

  it('has no button when every tag is shown already', async () => {
    const page = await openWith(statistics({ tags: manyTags(10) }));

    expect(bars(page, 'tags')).toHaveLength(10);
    expect(find(page, 'tags').find('button').exists()).toBe(false);
  });

  it('names the decades and the runtime bands, scaled to the busiest one', async () => {
    const page = await openWith(statistics());

    expect(find(page, 'decades').text()).toContain('1970s');
    expect(bars(page, 'decades')).toEqual([
      { value: '1', max: '4' },
      { value: '0', max: '4' },
      { value: '4', max: '4' },
    ]);
    // The band labels are read off the bounds the API describes them with.
    const runtimes = find(page, 'runtimes').text().replace(/\s+/g, ' ');
    expect(runtimes).toContain('Under 90 min');
    expect(runtimes).toContain('90–120 min');
    expect(runtimes).toContain('150 min and up');
  });

  it('says what the decades and the runtime bands leave out', async () => {
    const page = await openWith(
      statistics({
        viewingsWithoutReleaseDate: 2,
        viewingsWithoutRuntime: 4,
      }),
    );

    expect(find(page, 'without-release-date').text()).toContain(
      '2 viewings of movies that do not say when they came out',
    );
    expect(find(page, 'without-runtime').text().replace(/\s+/g, ' ')).toContain(
      'Over 8 of 12 viewings',
    );
  });

  it('counts movies without a genre instead of dropping them', async () => {
    const page = await openWith(statistics({ viewingsWithoutGenre: 3 }));

    expect(find(page, 'without-genre').text()).toContain('3 viewings of movies without a genre');
  });

  it('links each footnote to the diary entries it leaves out', async () => {
    // "1 viewings of movies that do not say when they came out" should answer *which*.
    const page = await openWith(
      statistics({
        viewingsWithoutGenre: 3,
        viewingsWithoutReleaseDate: 2,
        viewingsWithoutRuntime: 4,
      }),
    );

    expect(find(page, 'without-genre').get('a').attributes('href')).toBe(
      '/diary?missing=genre&from=2026-01-01&to=2026-12-31',
    );
    expect(find(page, 'without-release-date').get('a').attributes('href')).toBe(
      '/diary?missing=releaseDate&from=2026-01-01&to=2026-12-31',
    );
    expect(find(page, 'without-runtime').get('a').attributes('href')).toBe(
      '/diary?missing=runtime&from=2026-01-01&to=2026-12-31',
    );
  });

  it('invites the user to log something when the diary is empty', async () => {
    const page = await openWith(EMPTY);

    expect(text(page)).toContain('Log a viewing and this page fills up');
    expect(page.find('[data-test="months"]').exists()).toBe(false);
  });

  it('reports a failure instead of showing an empty page', async () => {
    const { page } = await open();

    backend.expectOne('/api/statistics').flush({ title: 'Server error' }, { status: 500 });
    await flushPromises();

    expect(page.find('.notification.is-danger').exists()).toBe(true);
    expect(page.find('[data-test="viewings"]').exists()).toBe(false);
  });
});
