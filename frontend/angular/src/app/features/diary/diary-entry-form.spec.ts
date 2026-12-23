import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { DiaryEntryForm } from './diary-entry-form';

describe('Diary entry form: tag suggestions', () => {
  let http: HttpTestingController;
  let harness: RouterTestingHarness;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: 'diary/new', component: DiaryEntryForm }]),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    harness = await RouterTestingHarness.create('/diary/new');
    http.expectOne('/api/diary-entries/tags').flush(['cinema', 'date night']);
    http.expectOne('/api/watchlist/tags').flush(['cinema', 'must see']);
    await harness.fixture.whenStable();
  });

  afterEach(() => http.verify());

  const page = () => harness.routeNativeElement!;
  const field = () => page().querySelector<HTMLInputElement>('#tags')!;
  const options = () =>
    Array.from(page().querySelectorAll('[role=option]'), (o) => o.textContent!.trim());
  async function type(text: string) {
    field().value = text;
    field().dispatchEvent(new Event('input'));
    await harness.fixture.whenStable();
  }
  async function press(key: string) {
    field().dispatchEvent(new KeyboardEvent('keydown', { key, cancelable: true }));
    await harness.fixture.whenStable();
  }

  it('suggests the tags of the diary and the watchlist for the one being typed', async () => {
    expect(options()).toEqual([]);

    field().dispatchEvent(new Event('focus'));
    await harness.fixture.whenStable();
    expect(options()).toEqual(['cinema', 'date night', 'must see']);

    await type('cinema, NIG');
    expect(options()).toEqual(['date night']);

    page().querySelector<HTMLElement>('[role=option]')!.click();
    await harness.fixture.whenStable();
    expect(field().value).toBe('cinema, date night, ');
    expect(options()).toEqual(['must see']);
  });

  it('can pick a suggestion with the keyboard', async () => {
    await type('e');
    await press('ArrowDown');
    await press('ArrowDown');
    await press('Enter');

    expect(field().value).toBe('date night, ');

    await press('Escape');
    expect(options()).toEqual([]);
  });
});
