import { flushPromises, type VueWrapper } from '@vue/test-utils';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { createApi } from '../../core/api/api';
import { createHttp } from '../../core/api/http';
import type { DiaryShare as Share } from '../../core/api/models';
import { useFakeBackend } from '../../test/fake-backend';
import { mountRoute } from '../../test/services';
import DiaryShare from './DiaryShare.vue';

const TOKEN = 'ABCDEFGHJKMNPQRSTVWXYZ0123456789';
const SHARE: Share = {
  token: TOKEN,
  isEnabled: true,
  createdAt: '2026-11-03T12:00:00Z',
  updatedAt: '2026-11-03T12:00:00Z',
};

describe('DiaryShare', () => {
  const backend = useFakeBackend();

  afterEach(() => vi.restoreAllMocks());

  const button = (page: VueWrapper, label: string) =>
    page.findAll('button').find((candidate) => candidate.text() === label);
  const linkField = (page: VueWrapper) => page.find<HTMLInputElement>('#share-url');

  /** Renders the page; `share` is what `GET /api/diary-share` answers, null meaning 404 (never shared). */
  async function open(share: Share | null): Promise<VueWrapper> {
    const { page } = await mountRoute(
      '/diary/share',
      { path: '/diary/share', component: DiaryShare },
      { api: createApi(createHttp()) },
    );
    const request = backend.expectOne('/api/diary-share');
    if (share) {
      request.flush(share);
    } else {
      request.flush({ title: 'Not Found' }, { status: 404 });
    }
    await flushPromises();
    return page;
  }

  it('offers to create a link while the diary has never been shared', async () => {
    const page = await open(null);

    expect(linkField(page).exists()).toBe(false);
    expect(page.text()).toContain('Your diary is private');

    await button(page, 'Create a share link')!.trigger('click');
    const request = backend.expectOne('/api/diary-share');
    expect(request.method).toBe('PUT');
    expect(request.json).toEqual({ isEnabled: true });
    request.flush(SHARE);
    await flushPromises();

    expect(linkField(page).element.value).toContain(`/shared/diary/${TOKEN}`);
  });

  it('shows the link and copies it to the clipboard', async () => {
    const writeText = vi.fn().mockResolvedValue(undefined);
    Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true });
    const page = await open(SHARE);

    expect(linkField(page).element.value).toBe(`${location.origin}/shared/diary/${TOKEN}`);

    await button(page, 'Copy')!.trigger('click');
    await flushPromises();

    expect(writeText).toHaveBeenCalledWith(`${location.origin}/shared/diary/${TOKEN}`);
    expect(button(page, 'Copied')).toBeDefined();
  });

  it('keeps the link when sharing is turned off', async () => {
    const page = await open(SHARE);

    await button(page, 'Turn sharing off')!.trigger('click');
    const request = backend.expectOne('/api/diary-share');
    expect(request.json).toEqual({ isEnabled: false });
    // The server keeps the token, so the same link comes back.
    request.flush({ ...SHARE, isEnabled: false, updatedAt: '2026-11-03T13:00:00Z' });
    await flushPromises();

    expect(linkField(page).element.value).toContain(`/shared/diary/${TOKEN}`);
    expect(page.text()).toContain('Sharing is off');
    expect(button(page, 'Copy')!.attributes('disabled')).toBeDefined();
    expect(button(page, 'Turn sharing on')).toBeDefined();
  });

  it('replaces the link only after it is confirmed', async () => {
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false);
    const page = await open(SHARE);

    await button(page, 'New link')!.trigger('click');
    expect(confirm).toHaveBeenCalled();
    // Refused: nothing was sent, which the backend's verification after the test confirms.

    confirm.mockReturnValue(true);
    await button(page, 'New link')!.trigger('click');
    const request = backend.expectOne('/api/diary-share/token');
    expect(request.method).toBe('POST');
    request.flush({ ...SHARE, token: '0123456789ZYXWVTSRQPNMKJHGFEDCBA' });
    await flushPromises();

    expect(linkField(page).element.value).toContain(
      '/shared/diary/0123456789ZYXWVTSRQPNMKJHGFEDCBA',
    );
  });

  it('reports a failure instead of pretending the diary is private', async () => {
    const { page } = await mountRoute(
      '/diary/share',
      { path: '/diary/share', component: DiaryShare },
      { api: createApi(createHttp()) },
    );
    backend.expectOne('/api/diary-share').flush({ title: 'Server error' }, { status: 500 });
    await flushPromises();

    expect(page.find('.notification.is-danger').text()).toContain('Server error');
  });
});
