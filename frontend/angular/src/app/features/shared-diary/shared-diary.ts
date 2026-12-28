import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router } from '@angular/router';
import { catchError, combineLatest, map, of, switchMap, tap } from 'rxjs';
import { SharedDiaryApi } from '../../core/api/api';
import { ApiError, toApiError } from '../../core/api/api-error';
import { DiaryEntry, SharedDiary as Shared } from '../../core/api/models';
import { formatDay, formatMonth, yearOf } from '../../shared/dates';
import { ErrorNotification } from '../../shared/error-notification';
import { Pagination } from '../../shared/pagination';
import { Poster } from '../../shared/poster';
import { Rating } from '../../shared/rating';

const PAGE_SIZE = 25;

interface MonthGroup {
  /** "YYYY-MM" */
  key: string;
  label: string;
  entries: DiaryEntry[];
}

/**
 * A diary somebody shared by link, for whoever has the link: read-only, without signing in, and with no way
 * into the rest of that user's account. An unknown link, or one whose owner turned sharing off, looks the same.
 */
@Component({
  selector: 'app-shared-diary',
  imports: [Rating, Poster, Pagination, ErrorNotification],
  templateUrl: './shared-diary.html',
})
export class SharedDiary {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly api = inject(SharedDiaryApi);

  protected readonly yearOf = yearOf;
  protected readonly formatDay = formatDay;

  protected readonly diary = signal<Shared | null>(null);
  protected readonly loading = signal(true);
  /** The link is unknown, or its owner turned sharing off: a visitor cannot tell the two apart. */
  protected readonly unknownLink = signal(false);
  protected readonly error = signal<ApiError | null>(null);

  /** The current page's entries grouped by month, in the order the API returned them. */
  protected readonly groups = computed<MonthGroup[]>(() => {
    const groups: MonthGroup[] = [];
    for (const entry of this.diary()?.entries.items ?? []) {
      const key = entry.watchedOn.slice(0, 7);
      let group = groups.at(-1);
      if (group?.key !== key) {
        group = { key, label: formatMonth(entry.watchedOn), entries: [] };
        groups.push(group);
      }
      group.entries.push(entry);
    }
    return groups;
  });

  constructor() {
    combineLatest([this.route.paramMap, this.route.queryParamMap])
      .pipe(
        map(([params, query]) => ({
          token: params.get('token') ?? '',
          page: Number(query.get('page')) || 1,
        })),
        tap(() => this.loading.set(true)),
        switchMap(({ token, page }) =>
          this.api.get(token, { page, pageSize: PAGE_SIZE }).pipe(
            tap(() => {
              this.error.set(null);
              this.unknownLink.set(false);
            }),
            catchError((error: unknown) => {
              if (error instanceof HttpErrorResponse && error.status === 404) {
                this.unknownLink.set(true);
              } else {
                this.error.set(toApiError(error));
              }
              return of(null);
            }),
          ),
        ),
        takeUntilDestroyed(),
      )
      .subscribe((diary) => {
        this.diary.set(diary);
        this.loading.set(false);
      });
  }

  protected goToPage(page: number): void {
    this.router.navigate([], { queryParams: { page }, queryParamsHandling: 'merge' });
  }
}
