import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Observable } from 'rxjs';
import { DiaryShareApi } from '../../core/api/api';
import { ApiError, toApiError } from '../../core/api/api-error';
import { DiaryShare as Share } from '../../core/api/models';
import { formatDateTime } from '../../shared/dates';
import { ErrorNotification } from '../../shared/error-notification';

/**
 * The share link of the user's own diary: turning it on and off (which keeps the link), handing it out, and
 * replacing it when it reached someone it should not have.
 */
@Component({
  selector: 'app-diary-share',
  imports: [RouterLink, ErrorNotification],
  templateUrl: './diary-share.html',
})
export class DiaryShare {
  private readonly api = inject(DiaryShareApi);

  protected readonly formatDateTime = formatDateTime;

  /** The share, or null while the diary has never been shared. */
  protected readonly share = signal<Share | null>(null);
  protected readonly loading = signal(true);
  protected readonly saving = signal(false);
  protected readonly copied = signal(false);
  protected readonly error = signal<ApiError | null>(null);

  /** The link to hand out, or null while the diary has never been shared. */
  protected readonly shareUrl = computed(() => {
    const share = this.share();
    return share ? `${location.origin}/shared/diary/${share.token}` : null;
  });

  constructor() {
    this.api.get().subscribe({
      next: (share) => {
        this.share.set(share);
        this.loading.set(false);
      },
      error: (error: unknown) => {
        // 404 only means that the diary has never been shared, which is the normal starting point.
        if (error instanceof HttpErrorResponse && error.status === 404) {
          this.share.set(null);
        } else {
          this.error.set(toApiError(error));
        }
        this.loading.set(false);
      },
    });
  }

  protected setEnabled(isEnabled: boolean): void {
    this.save(this.api.setEnabled(isEnabled));
  }

  protected regenerate(): void {
    if (
      !confirm(
        'Replace the link with a new one? Everybody who has the current link loses access to your diary.',
      )
    ) {
      return;
    }
    this.save(this.api.regenerate());
  }

  protected async copy(): Promise<void> {
    const url = this.shareUrl();
    if (!url) {
      return;
    }

    try {
      await navigator.clipboard.writeText(url);
      this.copied.set(true);
      setTimeout(() => this.copied.set(false), 2000);
    } catch {
      // No clipboard permission (or no clipboard at all): the link is in the field, ready to be copied by hand.
      this.copied.set(false);
    }
  }

  private save(request: Observable<Share>): void {
    this.saving.set(true);
    this.copied.set(false);
    request.subscribe({
      next: (share) => {
        this.share.set(share);
        this.error.set(null);
        this.saving.set(false);
      },
      error: (error: unknown) => {
        this.error.set(toApiError(error));
        this.saving.set(false);
      },
    });
  }
}
