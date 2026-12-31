<script setup lang="ts">
import { computed, onWatcherCleanup, ref, watch } from 'vue';
import { RouterLink, useRouter } from 'vue-router';
import { useApi } from '../../core/api/api';
import { toApiError, type ApiError } from '../../core/api/api-error';
import type { RuntimeViewings, Statistics, StatisticsQuery, TagMatch } from '../../core/api/models';
import { formatDate } from '../../shared/dates';
import ErrorNotification from '../../shared/ErrorNotification.vue';
import { mergeQuery } from '../../shared/query';
import { formatRating } from '../../shared/rating-format';
import TagFilter from '../../shared/TagFilter.vue';
import { filterTags } from '../../shared/tags';
import { diaryFilters, monthLabel, parsePeriod, weekdayLabel, yearOptions } from './filters';

/** How many tags are shown at first: enough to see a habit, few enough to read. */
const TOP_TAGS = 10;

/** The filters, from the route's query parameters. */
const props = defineProps<{ period?: string; tag?: string[]; tagMatch?: string }>();

const router = useRouter();
const api = useApi();

const statistics = ref<Statistics | null>(null);
const loading = ref(true);
/** Whether there is no answer for the filters. The totals and the filters are still there then. */
const failed = ref(false);
const error = ref<ApiError | null>(null);

/** The filters of everything but the totals, which are those of the whole diary. */
const query = computed<StatisticsQuery>(() => ({
  period: parsePeriod(props.period),
  tag: filterTags(props.tag),
  tagMatch: props.tagMatch === 'all' ? 'all' : undefined,
}));
const years = computed(() =>
  statistics.value ? yearOptions(statistics.value, query.value.period) : [],
);

/** Loads the statistics for the filters. Runs as the watcher's callback, see below. */
async function load(): Promise<void> {
  // Runs when the next load starts (or the component goes away), so the answer to this
  // request is ignored. Must be called before the first `await`.
  let outdated = false;
  onWatcherCleanup(() => (outdated = true));

  loading.value = true;
  let loaded: Statistics | null = null;
  let failure: ApiError | null = null;
  try {
    loaded = await api.statistics.get(query.value);
  } catch (caught) {
    failure = toApiError(caught);
  }
  if (outdated) {
    return;
  }
  // The previous answer stays, for the totals and the filters.
  statistics.value = loaded ?? statistics.value;
  failed.value = !loaded;
  error.value = failure;
  loading.value = false;
}

// What the request depends on: the match mode means nothing without tags.
watch(
  () => JSON.stringify({ ...query.value, tagMatch: query.value.tag && query.value.tagMatch }),
  load,
  { immediate: true },
);

function updateFilter(changes: Parameters<typeof mergeQuery>[1]): void {
  router.push({ query: mergeQuery(router.currentRoute.value.query, changes) });
}

function onTagMatch(match: TagMatch): void {
  // "any" is the default, so it needs no parameter.
  updateFilter({ tagMatch: match === 'all' ? 'all' : undefined });
}

/** Bars are drawn against the busiest row, so the tallest one always fills its track. */
const most = (rows: { viewings: number }[] | undefined): number =>
  // At least one, so that a diary without a viewing does not divide by zero.
  Math.max(1, ...(rows ?? []).map((row) => row.viewings));

const mostPerMonth = computed(() => most(statistics.value?.viewingsPerMonth));
const mostPerWeekday = computed(() => most(statistics.value?.viewingsPerWeekday));
const mostPerRating = computed(() => most(statistics.value?.ratings));
const mostPerGenre = computed(() => most(statistics.value?.genres));
const mostPerDecade = computed(() => most(statistics.value?.decades));
const mostPerRuntime = computed(() => most(statistics.value?.runtimes));
const mostPerTag = computed(() => most(statistics.value?.tags));

const total = (rows: { viewings: number }[] | undefined): number =>
  (rows ?? []).reduce((sum, row) => sum + row.viewings, 0);
const ratedViewings = computed(() => total(statistics.value?.ratings));
const viewingsWithRuntime = computed(() => total(statistics.value?.runtimes));

const showAllTags = ref(false);
/** The tags come most used first, so the first ones are the top ones. */
const shownTags = computed(() => {
  const tags = statistics.value?.tags ?? [];
  return showAllTags.value ? tags : tags.slice(0, TOP_TAGS);
});

/** Whole hours, which is how long a diary is talked about. */
const hours = computed(() => Math.round((statistics.value?.totals.runtimeMinutes ?? 0) / 60));

/** A runtime band as it is read, from the bounds the API describes it with. */
const runtimeLabel = (band: RuntimeViewings): string => {
  if (band.toMinutes === null) {
    return `${band.fromMinutes} min and up`;
  }
  return band.fromMinutes === 0
    ? `Under ${band.toMinutes} min`
    : `${band.fromMinutes}–${band.toMinutes} min`;
};

/** The rating in stars, as it is shown, from the half stars the API counts in. */
const stars = (halfStars: number | null): string =>
  halfStars === null ? '–' : (halfStars / 2).toFixed(1);
</script>

<template>
  <h1 class="title">Statistics</h1>
  <p class="subtitle is-6 has-text-grey">What your diary adds up to.</p>

  <ErrorNotification :error="error" @dismiss="error = null" />

  <progress v-if="loading && !statistics" class="progress is-small is-link" max="100">
    Loading…
  </progress>

  <template v-if="statistics">
    <div v-if="statistics.totals.viewings === 0" class="notification">
      Log a viewing and this page fills up.
    </div>
    <template v-else>
      <nav class="level">
        <div class="level-item has-text-centered">
          <div>
            <p class="heading">Viewings</p>
            <p class="title" data-test="viewings">{{ statistics.totals.viewings }}</p>
          </div>
        </div>
        <div class="level-item has-text-centered">
          <div>
            <p class="heading">Movies</p>
            <p class="title">{{ statistics.totals.movies }}</p>
          </div>
        </div>
        <div class="level-item has-text-centered">
          <div>
            <p class="heading">Hours</p>
            <p class="title" data-test="hours">{{ hours }}</p>
          </div>
        </div>
        <div class="level-item has-text-centered">
          <div>
            <p class="heading">Average</p>
            <p class="title" data-test="average">{{ stars(statistics.totals.averageRating) }}</p>
          </div>
        </div>
        <div class="level-item has-text-centered">
          <div>
            <p class="heading">Streak</p>
            <p class="title" data-test="streak">{{ statistics.totals.currentStreakDays }}</p>
          </div>
        </div>
      </nav>

      <p class="has-text-grey mb-5" data-test="footnotes">
        {{ statistics.totals.rewatches }} rewatches · {{ statistics.totals.liked }} liked ·
        {{ statistics.totals.reviews }} reviews · longest streak
        {{ statistics.totals.longestStreakDays }} days
        <template v-if="statistics.totals.ratedViewings < statistics.totals.viewings">
          · average over {{ statistics.totals.ratedViewings }} rated
        </template>
        <template v-if="statistics.totals.viewingsWithKnownRuntime < statistics.totals.viewings">
          · hours over {{ statistics.totals.viewingsWithKnownRuntime }} of
          {{ statistics.totals.viewings }} viewings
        </template>
        <template v-if="statistics.totals.firstViewingOn">
          · since {{ formatDate(statistics.totals.firstViewingOn) }}
        </template>
      </p>

      <div class="box" data-test="filters">
        <div class="field">
          <label class="label" for="period">Period</label>
          <div class="control">
            <div class="select">
              <select
                id="period"
                :value="query.period ?? ''"
                @change="
                  updateFilter({ period: ($event.target as HTMLSelectElement).value || undefined })
                "
              >
                <option value="">This year</option>
                <option value="allTime">All time</option>
                <option v-for="year in years" :key="year" :value="year">{{ year }}</option>
              </select>
            </div>
          </div>
        </div>
        <TagFilter
          :tags="statistics.allTags"
          :selected="query.tag ?? []"
          :match="query.tagMatch ?? 'any'"
          items="viewings"
          @change="(tag) => updateFilter({ tag })"
          @match-change="onTagMatch"
        />
      </div>

      <div v-if="!failed" data-test="views" :aria-busy="loading">
        <details class="mb-5" open>
          <summary class="is-clickable mb-3">
            <h2 class="title is-5 is-inline">Viewings per month</h2>
          </summary>
          <div class="box">
            <div data-test="months">
              <div v-for="month in statistics.viewingsPerMonth" :key="month.month" class="mb-3">
                <div class="is-flex is-justify-content-space-between is-size-7 has-text-grey">
                  <span>{{ monthLabel(month) }}</span>
                  <span>{{ month.viewings }}</span>
                </div>
                <progress
                  class="progress is-small is-link"
                  :value="month.viewings"
                  :max="mostPerMonth"
                >
                  {{ month.viewings }}
                </progress>
              </div>
            </div>
          </div>
        </details>

        <details class="mb-5" open>
          <summary class="is-clickable mb-3">
            <h2 class="title is-5 is-inline">Viewings per weekday</h2>
          </summary>
          <div class="box">
            <div data-test="weekdays">
              <div
                v-for="weekday in statistics.viewingsPerWeekday"
                :key="weekday.weekday"
                class="mb-3"
              >
                <div class="is-flex is-justify-content-space-between is-size-7 has-text-grey">
                  <span>{{ weekdayLabel(weekday) }}</span>
                  <span>{{ weekday.viewings }}</span>
                </div>
                <progress
                  class="progress is-small is-link"
                  :value="weekday.viewings"
                  :max="mostPerWeekday"
                >
                  {{ weekday.viewings }}
                </progress>
              </div>
            </div>
          </div>
        </details>

        <details class="mb-5" open>
          <summary class="is-clickable mb-3">
            <h2 class="title is-5 is-inline">Ratings</h2>
          </summary>
          <div class="box" data-test="ratings">
            <div v-for="rating in statistics.ratings" :key="rating.rating" class="mb-3">
              <div class="is-flex is-justify-content-space-between is-size-7 has-text-grey">
                <span>{{ formatRating(rating.rating) }}</span>
                <span>{{ rating.viewings }}</span>
              </div>
              <progress
                class="progress is-small is-warning"
                :value="rating.viewings"
                :max="mostPerRating"
              >
                {{ rating.viewings }}
              </progress>
            </div>
            <p v-if="ratedViewings === 0" class="has-text-grey">No rated viewings.</p>
          </div>
        </details>

        <details class="mb-5" open>
          <summary class="is-clickable mb-3">
            <h2 class="title is-5 is-inline">Genres</h2>
          </summary>
          <div class="box" data-test="genres">
            <div v-for="genre in statistics.genres" :key="genre.name" class="mb-3">
              <div class="is-flex is-justify-content-space-between is-size-7 has-text-grey">
                <span>{{ genre.name }}</span>
                <span>{{ genre.viewings }} · {{ stars(genre.averageRating) }}</span>
              </div>
              <progress
                class="progress is-small is-info"
                :value="genre.viewings"
                :max="mostPerGenre"
              >
                {{ genre.viewings }}
              </progress>
            </div>
            <p
              v-if="statistics.viewingsWithoutGenre"
              class="has-text-grey"
              data-test="without-genre"
            >
              <RouterLink :to="{ path: '/diary', query: diaryFilters('genre', statistics, query) }"
                >{{ statistics.viewingsWithoutGenre }} viewings of movies without a
                genre</RouterLink
              >.
            </p>
            <p v-else-if="statistics.genres.length === 0" class="has-text-grey">Nothing to show.</p>
          </div>
        </details>

        <details class="mb-5" open>
          <summary class="is-clickable mb-3">
            <h2 class="title is-5 is-inline">Decades</h2>
          </summary>
          <div class="box" data-test="decades">
            <div v-for="decade in statistics.decades" :key="decade.decade" class="mb-3">
              <div class="is-flex is-justify-content-space-between is-size-7 has-text-grey">
                <span>{{ decade.decade }}s</span>
                <span>{{ decade.viewings }}</span>
              </div>
              <progress
                class="progress is-small is-primary"
                :value="decade.viewings"
                :max="mostPerDecade"
              >
                {{ decade.viewings }}
              </progress>
            </div>
            <p
              v-if="statistics.viewingsWithoutReleaseDate"
              class="has-text-grey"
              data-test="without-release-date"
            >
              <RouterLink
                :to="{ path: '/diary', query: diaryFilters('releaseDate', statistics, query) }"
                >{{ statistics.viewingsWithoutReleaseDate }} viewings of movies that do not say when
                they came out</RouterLink
              >.
            </p>
            <p v-else-if="statistics.decades.length === 0" class="has-text-grey">
              Nothing to show.
            </p>
          </div>
        </details>

        <details class="mb-5" open>
          <summary class="is-clickable mb-3">
            <h2 class="title is-5 is-inline">Runtimes</h2>
          </summary>
          <div class="box" data-test="runtimes">
            <div v-for="band in statistics.runtimes" :key="band.fromMinutes" class="mb-3">
              <div class="is-flex is-justify-content-space-between is-size-7 has-text-grey">
                <span>{{ runtimeLabel(band) }}</span>
                <span>{{ band.viewings }}</span>
              </div>
              <progress
                class="progress is-small is-danger"
                :value="band.viewings"
                :max="mostPerRuntime"
              >
                {{ band.viewings }}
              </progress>
            </div>
            <p
              v-if="statistics.viewingsWithoutRuntime"
              class="has-text-grey"
              data-test="without-runtime"
            >
              Over {{ viewingsWithRuntime }} of
              {{ viewingsWithRuntime + statistics.viewingsWithoutRuntime }} viewings;
              <RouterLink
                :to="{ path: '/diary', query: diaryFilters('runtime', statistics, query) }"
                >the others do not say how long they are</RouterLink
              >.
            </p>
          </div>
        </details>

        <details class="mb-5" open>
          <summary class="is-clickable mb-3">
            <h2 class="title is-5 is-inline">Tags</h2>
          </summary>
          <div class="box" data-test="tags">
            <div v-for="tag in shownTags" :key="tag.tag" class="mb-3">
              <div class="is-flex is-justify-content-space-between is-size-7 has-text-grey">
                <span>{{ tag.tag }}</span>
                <span>{{ tag.viewings }} · {{ stars(tag.averageRating) }}</span>
              </div>
              <progress
                class="progress is-small is-success"
                :value="tag.viewings"
                :max="mostPerTag"
              >
                {{ tag.viewings }}
              </progress>
            </div>
            <button
              v-if="statistics.tags.length > TOP_TAGS"
              type="button"
              class="button is-small"
              :aria-expanded="showAllTags"
              @click="showAllTags = !showAllTags"
            >
              {{ showAllTags ? `Show top ${TOP_TAGS}` : `Show all ${statistics.tags.length} tags` }}
            </button>
            <p v-if="statistics.tags.length === 0" class="has-text-grey">No tagged viewings.</p>
          </div>
        </details>
      </div>
    </template>
  </template>
</template>
