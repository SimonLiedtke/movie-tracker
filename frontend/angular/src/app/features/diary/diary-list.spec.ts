import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { DiaryList } from './diary-list';

const EMPTY = { items: [], page: 1, pageSize: 25, totalCount: 0 };

describe('Diary tag filter', () => {
  let http: HttpTestingController;
  let harness: RouterTestingHarness;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: 'diary', component: DiaryList }]),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    harness = await RouterTestingHarness.create();
  });

  afterEach(() => http.verify());

  const page = () => harness.routeNativeElement as HTMLElement;
  const tagButtons = () =>
    Array.from(
      page().querySelectorAll<HTMLButtonElement>('[aria-labelledby=tag-filter-label] button'),
    );
  const labels = (buttons: HTMLButtonElement[]) => buttons.map((b) => b.textContent!.trim());
  const selected = () =>
    labels(tagButtons().filter((b) => b.getAttribute('aria-pressed') === 'true'));
  /** `filter` is the start of the query string, e.g. `tag=horror&`. */
  const listRequest = (filter = '') =>
    http.expectOne(`/api/diary-entries?${filter}page=1&pageSize=25`);

  async function open(target: string, filter: string, knownTags: string[]) {
    await harness.navigateByUrl(target, DiaryList);
    http.expectOne('/api/diary-entries/tags').flush(knownTags);
    listRequest(filter).flush(EMPTY);
    await harness.fixture.whenStable();
  }

  async function click(tag: string, filter: string) {
    tagButtons()
      .find((b) => b.textContent!.trim() === tag)!
      .click();
    await harness.fixture.whenStable();
    listRequest(filter).flush(EMPTY);
    await harness.fixture.whenStable();
  }

  it('offers every tag of the diary, and selects and deselects several', async () => {
    await open('/diary', '', ['cinema', 'horror']);
    expect(labels(tagButtons())).toEqual(['cinema', 'horror']);
    expect(selected()).toEqual([]);

    await click('horror', 'tag=horror&');
    await click('cinema', 'tag=cinema&tag=horror&');
    expect(selected()).toEqual(['cinema', 'horror']);
    expect(TestBed.inject(Router).url).toBe('/diary?tag=cinema&tag=horror');

    await click('cinema', 'tag=horror&');
    await click('horror', '');
    expect(TestBed.inject(Router).url).toBe('/diary');
  });

  it('lists what has any of the selected tags, or all of them', async () => {
    await open('/diary?tag=cinema&tag=horror', 'tag=cinema&tag=horror&', ['cinema', 'horror']);
    const match = (label: string) =>
      Array.from(
        page().querySelectorAll<HTMLButtonElement>('[aria-labelledby=tag-match-label] button'),
      ).find((b) => b.textContent!.trim() === label)!;
    expect(match('Any of them').getAttribute('aria-pressed')).toBe('true');

    match('All of them').click();
    await harness.fixture.whenStable();
    http
      .expectOne('/api/diary-entries?tag=cinema&tag=horror&page=1&pageSize=25&tagMatch=all')
      .flush(EMPTY);
    await harness.fixture.whenStable();
    expect(match('All of them').getAttribute('aria-pressed')).toBe('true');
    expect(TestBed.inject(Router).url).toContain('tagMatch=all');

    match('Any of them').click();
    await harness.fixture.whenStable();
    listRequest('tag=cinema&tag=horror&').flush(EMPTY);
    expect(TestBed.inject(Router).url).not.toContain('tagMatch');
  });

  it('keeps a selected tag that no entry has, so that it can be deselected', async () => {
    await open('/diary?tag=Gone', 'tag=gone&', ['cinema']);

    expect(labels(tagButtons())).toEqual(['cinema', 'gone']);
    expect(selected()).toEqual(['gone']);
  });

  it('says that there are no tags if the diary has none', async () => {
    await open('/diary', '', []);

    expect(tagButtons()).toHaveLength(0);
    expect(page().textContent).toContain('No tags yet.');
  });
});

describe('Diary filter for what a movie does not say', () => {
  let http: HttpTestingController;
  let harness: RouterTestingHarness;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: 'diary', component: DiaryList }]),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    harness = await RouterTestingHarness.create();
  });

  afterEach(() => http.verify());

  const page = () => harness.routeNativeElement as HTMLElement;
  const select = () => page().querySelector<HTMLSelectElement>('select#missing')!;

  async function open(target: string, filter: string) {
    await harness.navigateByUrl(target, DiaryList);
    http.expectOne('/api/diary-entries/tags').flush([]);
    http.expectOne(`/api/diary-entries?${filter}page=1&pageSize=25`).flush(EMPTY);
    await harness.fixture.whenStable();
    harness.detectChanges();
  }

  it('offers everything a movie can be missing', async () => {
    await open('/diary', '');

    expect(Array.from(select().options).map((option) => option.textContent!.trim())).toEqual([
      'Nothing',
      'Release date',
      'Runtime',
      'Genre',
    ]);
  });

  it.each(['releaseDate', 'runtime', 'genre'])(
    'asks the API for %s from the URL',
    async (value) => {
      await open(`/diary?missing=${value}`, `missing=${value}&`);

      expect(select().value).toBe(value);
    },
  );

  it('drops a value the API does not know instead of asking for it', async () => {
    // The API answers 400 for an unknown value, so a typo in a hand-written URL must not be passed on.
    await open('/diary?missing=poster', '');

    expect(select().value).toBe('');
  });

  it('filters when one is picked, and goes back to the first page', async () => {
    // Not through `open`, which assumes the first page.
    await harness.navigateByUrl('/diary?page=3', DiaryList);
    http.expectOne('/api/diary-entries/tags').flush([]);
    http.expectOne('/api/diary-entries?page=3&pageSize=25').flush(EMPTY);
    await harness.fixture.whenStable();
    harness.detectChanges();

    select().value = 'genre';
    select().dispatchEvent(new Event('change'));
    await harness.fixture.whenStable();

    http.expectOne('/api/diary-entries?missing=genre&page=1&pageSize=25').flush(EMPTY);
    await harness.fixture.whenStable();
    expect(TestBed.inject(Router).url).toBe('/diary?missing=genre');
  });
});

describe('Diary filter for entries without tags', () => {
  let http: HttpTestingController;
  let harness: RouterTestingHarness;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: 'diary', component: DiaryList }]),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    harness = await RouterTestingHarness.create();
  });

  afterEach(() => http.verify());

  const page = () => harness.routeNativeElement as HTMLElement;
  const checkbox = () => page().querySelector<HTMLInputElement>('input#untagged')!;

  async function answer(query: string) {
    http.expectOne(`/api/diary-entries?${query}`).flush(EMPTY);
    await harness.fixture.whenStable();
    harness.detectChanges();
  }

  async function open(target: string, query: string) {
    await harness.navigateByUrl(target, DiaryList);
    http.expectOne('/api/diary-entries/tags').flush(['cinema']);
    await answer(query);
  }

  it('asks the API for untagged entries from the URL, and says so when nothing matches', async () => {
    await open('/diary?untagged=true', 'untagged=true&page=1&pageSize=25');

    expect(checkbox().checked).toBe(true);
    expect(page().querySelector('.notification')!.textContent).toContain('for this filter.');
  });

  it('replaces the selected tags and goes back to the first page when ticked', async () => {
    await open(
      '/diary?tag=cinema&tagMatch=all&page=3',
      'tag=cinema&page=3&pageSize=25&tagMatch=all',
    );
    expect(checkbox().checked).toBe(false);

    checkbox().click();
    await harness.fixture.whenStable();
    await answer('untagged=true&page=1&pageSize=25');
    expect(TestBed.inject(Router).url).toBe('/diary?untagged=true');

    checkbox().click();
    await harness.fixture.whenStable();
    await answer('page=1&pageSize=25');
    expect(TestBed.inject(Router).url).toBe('/diary');
  });

  it('is turned off by selecting a tag', async () => {
    await open('/diary?untagged=true', 'untagged=true&page=1&pageSize=25');

    page().querySelector<HTMLButtonElement>('[aria-labelledby=tag-filter-label] button')!.click();
    await harness.fixture.whenStable();
    await answer('tag=cinema&page=1&pageSize=25');

    expect(TestBed.inject(Router).url).toBe('/diary?tag=cinema');
    expect(checkbox().checked).toBe(false);
  });
});
