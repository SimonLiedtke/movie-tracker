import { Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { StatisticsApi } from '../../core/api/api';
import { ApiError, toApiError } from '../../core/api/api-error';
import { RuntimeViewings, Statistics as StatisticsData } from '../../core/api/models';
import { formatDate, formatMonth } from '../../shared/dates';
import { ErrorNotification } from '../../shared/error-notification';
import { formatRating } from '../../shared/rating';

/** How many tags are shown at first: enough to see a habit, few enough to read. */
const TOP_TAGS = 10;

@Component({
  selector: 'app-statistics',
  imports: [RouterLink, ErrorNotification],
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
  protected readonly mostPerDecade = computed(() => this.most(this.statistics()?.decades));
  protected readonly mostPerRuntime = computed(() => this.most(this.statistics()?.runtimes));
  protected readonly mostPerTag = computed(() => this.most(this.statistics()?.tags));

  protected readonly topTags = TOP_TAGS;
  protected readonly showAllTags = signal(false);
  /** The tags come most used first, so the first ones are the top ones. */
  protected readonly shownTags = computed(() => {
    const tags = this.statistics()?.tags ?? [];
    return this.showAllTags() ? tags : tags.slice(0, TOP_TAGS);
  });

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

  /** A runtime band as it is read, from the bounds the API describes it with. */
  protected runtimeLabel(band: RuntimeViewings): string {
    if (band.toMinutes === null) {
      return `${band.fromMinutes} min and up`;
    }
    return band.fromMinutes === 0
      ? `Under ${band.toMinutes} min`
      : `${band.fromMinutes}–${band.toMinutes} min`;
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
