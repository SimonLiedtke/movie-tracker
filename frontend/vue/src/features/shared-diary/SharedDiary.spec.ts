import { flushPromises, type VueWrapper } from '@vue/test-utils';
import { describe, expect, it } from 'vitest';
import { createApi } from '../../core/api/api';
import { createHttp } from '../../core/api/http';
import type { DiaryEntry, SharedDiary as Shared } from '../../core/api/models';
import { sharedDiaryProps } from '../../route-props';
import { useFakeBackend } from '../../test/fake-backend';
import { mountRoute } from '../../test/services';
import SharedDiary from './SharedDiary.vue';

const TOKEN = 'ABCDEFGHJKMNPQRSTVWXYZ0123456789';

const entry = (id: string, watchedOn: string, changes: Partial<DiaryEntry> = {}): DiaryEntry => ({
  id,
  movie: { id: `movie-${id}`, title: 'Alien', releaseDate: '1979-05-25', posterUrl: null },
  watchedOn,
  rating: 9,
  review: null,
  isRewatch: false,
  liked: false,
  tags: [],
  createdAt: '2026-11-01T10:00:00Z',
  ...changes,
});

const shared = (items: DiaryEntry[], { page = 1, totalCount = items.length } = {}): Shared => ({
  ownerName: 'Alice',
  entries: { items, page, pageSize: 25, totalCount },
});

describe('SharedDiary', () => {
  const backend = useFakeBackend();

  async function open(body: object, { query = '', status = 200 } = {}) {
    const mounted = await mountRoute(
      `/shared/diary/${TOKEN}${query}`,
      { path: '/shared/diary/:token', component: SharedDiary, props: sharedDiaryProps },
      { api: createApi(createHttp()) },
    );
    const page = new URLSearchParams(query.slice(1)).get('page') ?? '1';
    backend
      .expectOne(`/api/shared-diaries/${TOKEN}?page=${page}&pageSize=25`)
      .flush(body, { status });
    await flushPromises();
    return mounted;
  }

  const rows = (page: VueWrapper) => page.findAll('tbody tr');

  it('shows the owner and their viewings, grouped by month', async () => {
    const { page } = await open(
      shared([
        entry('1', '2026-10-31', { liked: true, tags: ['cinema'], review: 'Still terrifying.' }),
        entry('2', '2026-09-30', { isRewatch: true }),
      ]),
    );

    expect(page.find('.title').text()).toContain('Alice');
    expect(page.text()).toContain('2 viewings');
    expect(page.findAll('tbody')).toHaveLength(2);
    expect(page.findAll('tbody th').map((th) => th.text())).toEqual([
      'October 2026',
      'September 2026',
    ]);
    expect(page.text()).toContain('Still terrifying.');
    expect(page.text()).toContain('cinema');
  });

  it('offers nothing to click into the owner s account', async () => {
    const { page } = await open(shared([entry('1', '2026-10-31')]));

    // A visitor has no session, so there is nothing for them on the movie or edit pages.
    expect(rows(page).flatMap((row) => row.findAll('a'))).toEqual([]);
  });

  it('says that an unknown or switched-off link does not work', async () => {
    const { page } = await open({ title: 'Not Found' }, { status: 404 });

    expect(page.text()).toContain('This link does not work');
    expect(page.find('table').exists()).toBe(false);
  });

  it('shows an empty diary without pretending the link is broken', async () => {
    const { page } = await open(shared([]));

    expect(page.text()).toContain('This diary has no entries yet');
    expect(page.text()).not.toContain('This link does not work');
  });

  it('pages through a long diary', async () => {
    const { page, router } = await open(shared([entry('1', '2026-10-31')], { totalCount: 30 }));

    await page.find('.pagination-next').trigger('click');
    await flushPromises();
    backend
      .expectOne(`/api/shared-diaries/${TOKEN}?page=2&pageSize=25`)
      .flush(shared([entry('2', '2026-09-30')], { page: 2, totalCount: 30 }));
    await flushPromises();

    expect(router.currentRoute.value.fullPath).toBe(`/shared/diary/${TOKEN}?page=2`);
  });

  it('asks for the poster the share serves, not the owner s private one', async () => {
    const posterUrl = `/api/shared-diaries/${TOKEN}/movies/movie-1/poster`;
    const { page } = await open(
      shared([
        entry('1', '2026-10-31', {
          movie: { id: 'movie-1', title: 'Home Video', releaseDate: null, posterUrl },
        }),
      ]),
    );

    expect(page.find('img').attributes('src')).toBe(posterUrl);
  });
});
