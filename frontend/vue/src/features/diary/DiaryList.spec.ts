import { flushPromises, type VueWrapper } from '@vue/test-utils';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { createApi } from '../../core/api/api';
import { createHttp } from '../../core/api/http';
import type { DiaryEntry, PagedResponse } from '../../core/api/models';
import { diaryListProps } from '../../route-props';
import { useFakeBackend } from '../../test/fake-backend';
import { mountRoute } from '../../test/services';
import DiaryList from './DiaryList.vue';

const entry = (id: string, watchedOn: string, changes: Partial<DiaryEntry> = {}): DiaryEntry => ({
  id,
  movie: { id: 'm1', title: 'Alien', releaseDate: '1979-05-25', posterUrl: null },
  watchedOn,
  rating: null,
  review: null,
  isRewatch: false,
  liked: false,
  tags: [],
  createdAt: `${watchedOn}T20:00:00Z`,
  ...changes,
});

const ENTRIES = [
  entry('e1', '2026-11-07', { rating: 9, review: 'Still scary.', isRewatch: true, liked: true }),
  entry('e2', '2026-11-01', {
    movie: { id: 'm2', title: 'Heat', releaseDate: null, posterUrl: null },
  }),
  entry('e3', '2026-10-31', { rating: 3 }),
];

const paged = (
  items: DiaryEntry[],
  { page = 1, totalCount = items.length } = {},
): PagedResponse<DiaryEntry> => ({ items, page, pageSize: 25, totalCount });

describe('DiaryList', () => {
  const backend = useFakeBackend();

  afterEach(() => vi.restoreAllMocks());

  /** Opens the page and answers the request for the tags of the filter. */
  async function open(url = '/diary', knownTags: string[] = []) {
    const opened = await mountRoute(
      url,
      { path: '/diary', component: DiaryList, props: diaryListProps },
      { api: createApi(createHttp()) },
    );
    backend.expectOne('/api/diary-entries/tags').flush(knownTags);
    await flushPromises();
    return opened;
  }

  const diaryRequest = (query: string) => backend.expectOne(`/api/diary-entries?${query}`);
  const text = (page: VueWrapper) => page.text().replace(/\s+/g, ' ');

  async function openWith(
    entries: DiaryEntry[],
    url = '/diary',
    query = 'page=1&pageSize=25',
    knownTags: string[] = [],
  ) {
    const opened = await open(url, knownTags);
    diaryRequest(query).flush(paged(entries));
    await flushPromises();
    return opened;
  }

  it('groups the viewings by month', async () => {
    const { page } = await open();
    expect(page.find('progress').exists()).toBe(true);
    diaryRequest('page=1&pageSize=25').flush(paged(ENTRIES));
    await flushPromises();

    expect(page.find('progress').exists()).toBe(false);
    expect(text(page)).toContain('3 entries');
    expect(page.findAll('tbody').map((group) => group.get('th').text())).toEqual([
      'November 2026',
      'October 2026',
    ]);
    expect(page.findAll('tbody').map((group) => group.findAll('tr').length)).toEqual([3, 2]);
  });

  it('shows the day, the movie, the rating and the review of a viewing', async () => {
    const { page } = await openWith(ENTRIES);

    const rows = page.findAll('tbody tr:not(.has-background-light)');
    expect(rows.map((row) => row.get('td').text())).toEqual(['Sat 7', 'Sun 1', 'Sat 31']);
    expect(rows[0].findAll('td')[1].text()).toBe('Alien (1979)↻♥');
    expect(rows[0].findAll('td')[1].get('a').attributes('href')).toBe('/movies/m1');
    expect(rows[0].get('.rating-stars').text()).toBe('★★★★½');
    expect(rows[0].get('.pre-wrap').text()).toBe('Still scary.');
    expect(rows[1].findAll('td')[1].text()).toBe('Heat'); // No release date, no markers.
    expect(rows[1].find('.rating-stars').exists()).toBe(false);
    expect(rows[0].findAll('.buttons a').map((link) => link.attributes('href'))).toEqual([
      '/diary/e1/edit',
    ]);
  });

  it('says "1 entry" for one entry', async () => {
    const { page } = await openWith([ENTRIES[0]]);

    expect(text(page)).toContain('1 entry');
    expect(text(page)).not.toContain('1 entries');
  });

  it('invites to log the first viewing when the diary is empty', async () => {
    const { page } = await openWith([]);

    expect(text(page)).toContain('No diary entries yet. Log your first viewing.');
    expect(page.get('.notification a').attributes('href')).toBe('/diary/new');
    expect(page.find('table').exists()).toBe(false);
  });

  it('shows the period in the URL, and asks for it', async () => {
    const { page } = await openWith(
      [],
      '/diary?from=2026-10-01&to=2026-10-31&page=2',
      'from=2026-10-01&to=2026-10-31&page=2&pageSize=25',
    );

    expect(page.get<HTMLInputElement>('#from').element.value).toBe('2026-10-01');
    expect(page.get<HTMLInputElement>('#to').element.value).toBe('2026-10-31');
    expect(page.get('#from').attributes('max')).toBe('2026-10-31');
    expect(page.get('#to').attributes('min')).toBe('2026-10-01');
    expect(text(page)).toContain('No diary entries in this period.');
    expect(page.find('.notification a').exists()).toBe(false);
  });

  describe('tags', () => {
    const TAGGED = [
      entry('e1', '2026-11-07', { tags: ['cinema', 'horror'] }),
      entry('e2', '2026-11-01'),
    ];

    it('shows the tags of a viewing, each linking to the diary filtered by it', async () => {
      const { page } = await openWith(TAGGED);

      const rows = page.findAll('tbody tr:not(.has-background-light)');
      const links = rows[0].findAll('.tags a');
      expect(links.map((link) => link.text())).toEqual(['cinema', 'horror']);
      expect(links[1].attributes('href')).toBe('/diary?tag=horror');
      expect(rows[1].find('.tags').exists()).toBe(false);
    });

    const tagButtons = (page: VueWrapper) =>
      page.findAll('[aria-labelledby=tag-filter-label] button');
    const tagButton = (page: VueWrapper, tag: string) =>
      tagButtons(page).find((button) => button.text() === tag)!;
    const selected = (page: VueWrapper) =>
      tagButtons(page)
        .filter((button) => button.attributes('aria-pressed') === 'true')
        .map((button) => button.text());

    it('offers every tag of the diary in the tag filter', async () => {
      const { page } = await openWith(TAGGED, '/diary', 'page=1&pageSize=25', ['cinema', 'later']);

      expect(tagButtons(page).map((button) => button.text())).toEqual(['cinema', 'later']);
      expect(selected(page)).toEqual([]);
    });

    it('says that there are no tags if the diary has none', async () => {
      const { page } = await openWith(ENTRIES);

      expect(tagButtons(page)).toHaveLength(0);
      expect(text(page)).toContain('No tags yet.');
    });

    it('filters by the tags in the URL, highlights them and says so when nothing matches', async () => {
      const { page } = await openWith(
        [],
        '/diary?tag=Horror&tag=gone&page=1',
        'tag=gone&tag=horror&page=1&pageSize=25',
        ['horror'],
      );

      // A selected tag that no entry has is offered too, so that it can be deselected.
      expect(selected(page)).toEqual(['gone', 'horror']);
      expect(text(page)).toContain('No diary entries for this filter.');
      expect(page.findAll('button').map((button) => button.text())).toContain('Clear');
    });

    it('lists what has any of the selected tags, or all of them', async () => {
      const { page, router } = await openWith(
        ENTRIES,
        '/diary?tag=cinema&tag=horror',
        'tag=cinema&tag=horror&page=1&pageSize=25',
        ['cinema', 'horror'],
      );
      const match = (label: string) =>
        page
          .findAll('[aria-labelledby=tag-match-label] button')
          .find((button) => button.text() === label)!;
      expect(match('Any of them').attributes('aria-pressed')).toBe('true');

      await match('All of them').trigger('click');
      await flushPromises();
      diaryRequest('tag=cinema&tag=horror&page=1&pageSize=25&tagMatch=all').flush(paged([]));
      await flushPromises();
      expect(match('All of them').attributes('aria-pressed')).toBe('true');
      expect(router.currentRoute.value.query['tagMatch']).toBe('all');

      await match('Any of them').trigger('click');
      await flushPromises();
      diaryRequest('tag=cinema&tag=horror&page=1&pageSize=25').flush(paged(ENTRIES));
      await flushPromises();
      expect(router.currentRoute.value.query['tagMatch']).toBeUndefined();
    });

    it('highlights the tags of the filter', async () => {
      const { page } = await openWith(TAGGED, '/diary?tag=horror', 'tag=horror&page=1&pageSize=25');

      const [cinema, horror] = page.findAll('tbody .tags a');
      expect(cinema.classes()).toContain('is-light');
      expect(horror.classes()).not.toContain('is-light');
    });

    it('selects and deselects several tags, starting again at the first page', async () => {
      const { page, router } = await openWith(ENTRIES, '/diary?page=3', 'page=3&pageSize=25', [
        'cinema',
        'horror',
      ]);

      async function click(tag: string, query: string) {
        await tagButton(page, tag).trigger('click');
        await flushPromises();
        diaryRequest(`${query}page=1&pageSize=25`).flush(paged([ENTRIES[0]]));
        await flushPromises();
      }

      await click('horror', 'tag=horror&');
      await click('cinema', 'tag=cinema&tag=horror&');
      expect(router.currentRoute.value.query).toEqual({ tag: ['cinema', 'horror'] });
      expect(selected(page)).toEqual(['cinema', 'horror']);

      await click('cinema', 'tag=horror&');
      await click('horror', '');
      expect(router.currentRoute.value.query).toEqual({});
    });
  });

  describe('what a movie does not say', () => {
    it('offers everything a movie can be missing', async () => {
      const { page } = await openWith(ENTRIES);

      expect(page.findAll('#missing option').map((option) => option.text())).toEqual([
        'Nothing',
        'Release date',
        'Runtime',
        'Genre',
      ]);
    });

    it.each(['releaseDate', 'runtime', 'genre'])(
      'asks the API for %s from the URL',
      async (value) => {
        const { page } = await openWith(
          ENTRIES,
          `/diary?missing=${value}`,
          `missing=${value}&page=1&pageSize=25`,
        );

        expect(page.get<HTMLSelectElement>('#missing').element.value).toBe(value);
      },
    );

    it('drops a value the API does not know instead of asking for it', async () => {
      // The API answers 400 for an unknown value, so a typo in a hand-written URL must not be passed on.
      const { page } = await openWith(ENTRIES, '/diary?missing=poster', 'page=1&pageSize=25');

      expect(page.get<HTMLSelectElement>('#missing').element.value).toBe('');
    });

    it('filters by what is chosen, starting again at the first page', async () => {
      const { page, router } = await openWith(ENTRIES, '/diary?page=3', 'page=3&pageSize=25');

      await page.get('#missing').setValue('genre');
      await flushPromises();

      expect(router.currentRoute.value.query).toEqual({ missing: 'genre' });
      diaryRequest('missing=genre&page=1&pageSize=25').flush(paged([ENTRIES[0]]));
      await flushPromises();
    });
  });

  describe('entries without tags', () => {
    it('asks the API for them from the URL', async () => {
      const { page } = await openWith(
        ENTRIES,
        '/diary?untagged=true',
        'untagged=true&page=1&pageSize=25',
      );

      expect(page.get<HTMLInputElement>('#untagged').element.checked).toBe(true);
    });

    it.each(['untagged=true', 'missing=genre'])(
      'says so when nothing matches %s',
      async (filter) => {
        const { page } = await openWith([], `/diary?${filter}`, `${filter}&page=1&pageSize=25`);

        expect(text(page)).toContain('No diary entries for this filter.');
      },
    );

    it('replaces the selected tags and goes back to the first page when ticked', async () => {
      const { page, router } = await openWith(
        ENTRIES,
        '/diary?tag=cinema&tagMatch=all&page=3',
        'tag=cinema&page=3&pageSize=25&tagMatch=all',
        ['cinema'],
      );

      await page.get('#untagged').setValue(true);
      await flushPromises();
      expect(router.currentRoute.value.query).toEqual({ untagged: 'true' });
      diaryRequest('untagged=true&page=1&pageSize=25').flush(paged(ENTRIES));
      await flushPromises();

      await page.get('#untagged').setValue(false);
      await flushPromises();
      expect(router.currentRoute.value.query).toEqual({});
      diaryRequest('page=1&pageSize=25').flush(paged(ENTRIES));
      await flushPromises();
    });

    it('is turned off by selecting a tag', async () => {
      const { page, router } = await openWith(
        ENTRIES,
        '/diary?untagged=true',
        'untagged=true&page=1&pageSize=25',
        ['cinema'],
      );

      await page.get('[aria-labelledby=tag-filter-label] button').trigger('click');
      await flushPromises();

      expect(router.currentRoute.value.query).toEqual({ tag: ['cinema'] });
      diaryRequest('tag=cinema&page=1&pageSize=25').flush(paged(ENTRIES));
      await flushPromises();
      expect(page.get<HTMLInputElement>('#untagged').element.checked).toBe(false);
    });
  });

  describe('rating', () => {
    it('filters by the rating range in the URL and says so when nothing matches', async () => {
      const { page } = await openWith(
        [],
        '/diary?ratingFrom=4&ratingTo=8',
        'ratingFrom=4&ratingTo=8&page=1&pageSize=25',
      );

      expect(page.get<HTMLSelectElement>('#ratingFrom').element.value).toBe('4');
      expect(page.get<HTMLSelectElement>('#ratingTo').element.value).toBe('8');
      expect(text(page)).toContain('No diary entries for this filter.');
      expect(page.findAll('button').map((button) => button.text())).toContain('Clear');
    });

    it('does not offer a maximum below the minimum, nor a minimum above the maximum', async () => {
      const { page } = await openWith(
        ENTRIES,
        '/diary?ratingFrom=4&ratingTo=8',
        'ratingFrom=4&ratingTo=8&page=1&pageSize=25',
      );

      const disabled = (id: string) =>
        page
          .findAll(`#${id} option`)
          .filter((option) => option.attributes('disabled') !== undefined)
          .map((option) => (option.element as HTMLOptionElement).value);
      expect(disabled('ratingFrom')).toEqual(['9', '10']);
      expect(disabled('ratingTo')).toEqual(['1', '2', '3']);
    });

    it('filters by the rating that is chosen, starting again at the first page', async () => {
      const { page, router } = await openWith(ENTRIES, '/diary?page=3', 'page=3&pageSize=25');

      await page.get('#ratingFrom').setValue('7');
      await flushPromises();

      expect(router.currentRoute.value.query).toEqual({ ratingFrom: '7' });
      diaryRequest('ratingFrom=7&page=1&pageSize=25').flush(paged([ENTRIES[0]]));
      await flushPromises();

      await page.get('#ratingTo').setValue('9');
      await flushPromises();
      expect(router.currentRoute.value.query).toEqual({ ratingFrom: '7', ratingTo: '9' });
      diaryRequest('ratingFrom=7&ratingTo=9&page=1&pageSize=25').flush(paged([ENTRIES[0]]));
      await flushPromises();
    });

    it('removes the rating filter when "Any" is chosen', async () => {
      const { page, router } = await openWith(
        ENTRIES,
        '/diary?ratingFrom=7',
        'ratingFrom=7&page=1&pageSize=25',
      );

      await page.get('#ratingFrom').setValue('');
      await flushPromises();

      expect(router.currentRoute.value.query).toEqual({});
      diaryRequest('page=1&pageSize=25').flush(paged(ENTRIES));
      await flushPromises();
    });
  });

  it('has nothing to clear without a period', async () => {
    const { page } = await openWith(ENTRIES);

    expect(page.findAll('button').map((button) => button.text())).not.toContain('Clear');
  });

  it('changes the period, starting again at the first page', async () => {
    const { page, router } = await openWith(ENTRIES, '/diary?page=3', 'page=3&pageSize=25');

    await page.get('#from').setValue('2026-10-01');
    await flushPromises();

    expect(router.currentRoute.value.query).toEqual({ from: '2026-10-01' });
    diaryRequest('from=2026-10-01&page=1&pageSize=25').flush(paged([ENTRIES[2]]));
    await flushPromises();

    await page.get('#to').setValue('2026-10-31');
    await flushPromises();
    expect(router.currentRoute.value.query).toEqual({ from: '2026-10-01', to: '2026-10-31' });
    diaryRequest('from=2026-10-01&to=2026-10-31&page=1&pageSize=25').flush(paged([ENTRIES[2]]));
    await flushPromises();
  });

  it('clears the period', async () => {
    const { page, router } = await openWith(
      [],
      '/diary?from=2026-10-01',
      'from=2026-10-01&page=1&pageSize=25',
    );

    await page
      .findAll('button')
      .find((button) => button.text() === 'Clear')!
      .trigger('click');
    await flushPromises();

    expect(router.currentRoute.value.fullPath).toBe('/diary');
    diaryRequest('page=1&pageSize=25').flush(paged(ENTRIES));
    await flushPromises();
    expect(text(page)).toContain('3 entries');
  });

  it('goes to another page, keeping the period', async () => {
    const opened = await open('/diary?from=2026-10-01');
    diaryRequest('from=2026-10-01&page=1&pageSize=25').flush(paged(ENTRIES, { totalCount: 60 }));
    await flushPromises();

    await opened.page.findAll('.pagination-link')[1].trigger('click');
    await flushPromises();

    expect(opened.router.currentRoute.value.query).toEqual({ from: '2026-10-01', page: '2' });
    diaryRequest('from=2026-10-01&page=2&pageSize=25').flush(
      paged([ENTRIES[2]], { page: 2, totalCount: 60 }),
    );
    await flushPromises();
  });

  it('shows why the diary cannot be loaded, until it is dismissed', async () => {
    const { page } = await open();
    diaryRequest('page=1&pageSize=25').networkError();
    await flushPromises();

    expect(page.get('[role=alert]').text()).toContain('cannot be reached');
    await page.get('button.delete').trigger('click');
    expect(page.find('[role=alert]').exists()).toBe(false);
  });

  it('deletes a viewing after the user has confirmed, and loads the diary again', async () => {
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(true);
    const { page } = await openWith(ENTRIES);

    await page.findAll('tbody tr:not(.has-background-light)')[0].get('button').trigger('click');
    expect(confirm).toHaveBeenCalledWith(
      'Delete the diary entry for "Alien" from November 7, 2026?',
    );
    const request = backend.expectOne('/api/diary-entries/e1');
    expect(request.method).toBe('DELETE');
    request.flush(null, { status: 204, statusText: 'No Content' });
    await flushPromises();

    backend.expectOne('/api/diary-entries/tags').flush([]);
    diaryRequest('page=1&pageSize=25').flush(paged(ENTRIES.slice(1)));
    await flushPromises();
    expect(text(page)).toContain('2 entries');
  });

  it('does not delete a viewing unless the user confirms', async () => {
    vi.spyOn(window, 'confirm').mockReturnValue(false);
    const { page } = await openWith(ENTRIES);

    await page.get('tbody tr:not(.has-background-light) button').trigger('click');

    expect(text(page)).toContain('3 entries');
  });

  it('shows why a viewing could not be deleted', async () => {
    vi.spyOn(window, 'confirm').mockReturnValue(true);
    const { page } = await openWith(ENTRIES);

    await page.get('tbody tr:not(.has-background-light) button').trigger('click');
    backend
      .expectOne('/api/diary-entries/e1')
      .flush({ detail: 'Something broke.' }, { status: 500, statusText: 'Error' });
    await flushPromises();

    expect(page.get('[role=alert]').text()).toContain('Something broke.');
    expect(text(page)).toContain('3 entries'); // Still there.
  });

  it('goes to the last page when the page is gone, e.g. after deleting its only entry', async () => {
    vi.spyOn(window, 'confirm').mockReturnValue(true);
    const { page, router } = await open('/diary?page=3');
    diaryRequest('page=3&pageSize=25').flush(paged([ENTRIES[0]], { page: 3, totalCount: 51 }));
    await flushPromises();

    await page.get('tbody tr:not(.has-background-light) button').trigger('click');
    backend
      .expectOne('/api/diary-entries/e1')
      .flush(null, { status: 204, statusText: 'No Content' });
    await flushPromises();
    backend.expectOne('/api/diary-entries/tags').flush([]);
    // 50 entries are left: two pages. The third one is empty.
    diaryRequest('page=3&pageSize=25').flush(paged([], { page: 3, totalCount: 50 }));
    await flushPromises();

    expect(router.currentRoute.value.query).toEqual({ page: '2' });
    diaryRequest('page=2&pageSize=25').flush(paged([ENTRIES[1]], { page: 2, totalCount: 50 }));
    await flushPromises();
    expect(text(page)).toContain('50 entries');
  });
});
