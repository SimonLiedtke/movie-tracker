import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { DiaryShare } from './diary-share';

const TOKEN = 'ABCDEFGHJKMNPQRSTVWXYZ0123456789';
const SHARE = {
  token: TOKEN,
  isEnabled: true,
  createdAt: '2026-11-03T12:00:00Z',
  updatedAt: '2026-11-03T12:00:00Z',
};

describe('Diary share', () => {
  let http: HttpTestingController;
  let fixture: ComponentFixture<DiaryShare>;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
    vi.restoreAllMocks();
  });

  const page = () => fixture.nativeElement as HTMLElement;
  const button = (label: string) =>
    Array.from(page().querySelectorAll<HTMLButtonElement>('button')).find(
      (candidate) => candidate.textContent?.trim() === label,
    );
  const linkField = () => page().querySelector<HTMLInputElement>('#share-url');

  /** Renders the page; `share` is what `GET /api/diary-share` answers, null meaning 404 (never shared). */
  async function open(share: typeof SHARE | null): Promise<void> {
    fixture = TestBed.createComponent(DiaryShare);
    await fixture.whenStable();
    const request = http.expectOne('/api/diary-share');
    if (share) {
      request.flush(share);
    } else {
      request.flush({ title: 'Not Found' }, { status: 404, statusText: 'Not Found' });
    }
    await fixture.whenStable();
  }

  it('offers to create a link while the diary has never been shared', async () => {
    await open(null);

    expect(linkField()).toBeNull();
    expect(page().textContent).toContain('Your diary is private');
    expect(button('Create a share link')).toBeDefined();

    button('Create a share link')!.click();
    await fixture.whenStable();
    const request = http.expectOne('/api/diary-share');
    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual({ isEnabled: true });
    request.flush(SHARE);
    await fixture.whenStable();

    expect(linkField()!.value).toContain(`/shared/diary/${TOKEN}`);
  });

  it('shows the link and copies it to the clipboard', async () => {
    const writeText = vi.fn().mockResolvedValue(undefined);
    Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true });
    await open(SHARE);

    expect(linkField()!.value).toBe(`${location.origin}/shared/diary/${TOKEN}`);

    button('Copy')!.click();
    await fixture.whenStable();

    expect(writeText).toHaveBeenCalledWith(`${location.origin}/shared/diary/${TOKEN}`);
    expect(button('Copied')).toBeDefined();
  });

  it('keeps the link when sharing is turned off', async () => {
    await open(SHARE);

    button('Turn sharing off')!.click();
    await fixture.whenStable();
    const request = http.expectOne('/api/diary-share');
    expect(request.request.body).toEqual({ isEnabled: false });
    // The server keeps the token, so the same link comes back.
    request.flush({ ...SHARE, isEnabled: false, updatedAt: '2026-11-03T13:00:00Z' });
    await fixture.whenStable();

    expect(linkField()!.value).toContain(`/shared/diary/${TOKEN}`);
    expect(page().textContent).toContain('Sharing is off');
    expect(button('Copy')!.disabled).toBe(true);
    expect(button('Turn sharing on')).toBeDefined();
  });

  it('replaces the link only after it is confirmed', async () => {
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false);
    await open(SHARE);

    button('New link')!.click();
    await fixture.whenStable();
    expect(confirm).toHaveBeenCalled();
    // Refused: nothing was sent, and the link is unchanged.
    http.expectNone('/api/diary-share/token');

    confirm.mockReturnValue(true);
    button('New link')!.click();
    await fixture.whenStable();
    const request = http.expectOne('/api/diary-share/token');
    expect(request.request.method).toBe('POST');
    request.flush({ ...SHARE, token: '0123456789ZYXWVTSRQPNMKJHGFEDCBA' });
    await fixture.whenStable();

    expect(linkField()!.value).toContain('/shared/diary/0123456789ZYXWVTSRQPNMKJHGFEDCBA');
  });

  it('reports a failure instead of pretending the diary is private', async () => {
    fixture = TestBed.createComponent(DiaryShare);
    await fixture.whenStable();
    http
      .expectOne('/api/diary-share')
      .flush({ title: 'Server error' }, { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();

    expect(page().querySelector('.notification.is-danger')?.textContent).toContain('Server error');
  });
});
