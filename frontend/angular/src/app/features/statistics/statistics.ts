import { Component, computed, inject, signal } from '@angular/core';
import { StatisticsApi } from '../../core/api/api';
import { ApiError, toApiError } from '../../core/api/api-error';
import { Statistics as StatisticsData } from '../../core/api/models';
import { formatDate, formatMonth } from '../../shared/dates';
import { ErrorNotification } from '../../shared/error-notification';
import { formatRating } from '../../shared/rating';

@Component({
  selector: 'app-statistics',
  imports: [ErrorNotification],
  templateUrl: './statistics.html',
})
export class Statistics {
  private readonly statisticsApi = inject(StatisticsApi);

  protected readonly formatMonth = formatMonth;
  protected readonly formatDate = formatDate;
  protected readonly formatRating = formatRating;
  protected readonly statistics = signal<StatisticsData | null>(null);
  protected readonly loading = signal(true);
  protected readonly error = signal<ApiError | null>(null);

  /** Bars are drawn against the busiest row, so the tallest one always fills its track. */
  protected readonly mostPerMonth = computed(() => this.most(this.statistics()?.viewingsPerMonth));
  protected readonly mostPerRating = computed(() => this.most(this.statistics()?.ratings));
  protected readonly mostPerGenre = computed(() => this.most(this.statistics()?.genres));
  protected readonly mostPerTag = computed(() => this.most(this.statistics()?.tags));

  /** Whole hours, which is how long a diary is talked about. */
  protected readonly hours = computed(() =>
    Math.round((this.statistics()?.totals.runtimeMinutes ?? 0) / 60),
  );

  constructor() {
    this.statisticsApi.get().subscribe({
      next: (statistics) => {
        this.statistics.set(statistics);
        this.loading.set(false);
      },
      error: (error: unknown) => {
        this.error.set(toApiError(error));
        this.loading.set(false);
      },
    });
  }

  /** The rating in stars, as it is shown, from the half stars the API counts in. */
  protected stars(halfStars: number | null): string {
    return halfStars === null ? '–' : (halfStars / 2).toFixed(1);
  }

  private most(rows: { viewings: number }[] | undefined): number {
    // At least one, so that a diary without a viewing does not divide by zero.
    return Math.max(1, ...(rows ?? []).map((row) => row.viewings));
  }
}
