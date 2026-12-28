<script setup lang="ts">
import { computed, onWatcherCleanup, ref, watch } from 'vue';
import { useRouter } from 'vue-router';
import { useApi } from '../../core/api/api';
import { toApiError, type ApiError } from '../../core/api/api-error';
import type { DiaryEntry, SharedDiary } from '../../core/api/models';
import { formatDay, formatMonth, monthOf, yearOf } from '../../shared/dates';
import ErrorNotification from '../../shared/ErrorNotification.vue';
import Pagination from '../../shared/Pagination.vue';
import Poster from '../../shared/Poster.vue';
import { mergeQuery } from '../../shared/query';
import Rating from '../../shared/Rating.vue';

const PAGE_SIZE = 25;

interface MonthGroup {
  /** "YYYY-MM" */
  key: string;
  label: string;
  entries: DiaryEntry[];
}

/**
 * A diary somebody shared by link, for whoever has the link: read-only, without signing in, and with no way
 * into the rest of that user's account.
 */
const props = defineProps<{ token: string; page?: string }>();

const router = useRouter();
const api = useApi();

const query = computed(() => ({ token: props.token, page: Number(props.page) || 1 }));

const diary = ref<SharedDiary | null>(null);
const loading = ref(true);
/** The link is unknown, or its owner turned sharing off: a visitor cannot tell the two apart. */
const unknownLink = ref(false);
const error = ref<ApiError | null>(null);

/** The current page's entries grouped by month, in the order the API returned them. */
const groups = computed<MonthGroup[]>(() => {
  const groups: MonthGroup[] = [];
  for (const entry of diary.value?.entries.items ?? []) {
    const key = monthOf(entry.watchedOn);
    let group = groups.at(-1);
    if (group?.key !== key) {
      group = { key, label: formatMonth(entry.watchedOn), entries: [] };
      groups.push(group);
    }
    group.entries.push(entry);
  }
  return groups;
});

/** Loads the current page of the shared diary. Runs as the watcher's callback, see below. */
async function load(): Promise<void> {
  // Runs when the next load starts (or the component goes away), so the answer to this
  // request is ignored. Must be called before the first `await`.
  let outdated = false;
  onWatcherCleanup(() => (outdated = true));

  loading.value = true;
  try {
    const loaded = await api.sharedDiary.get(query.value.token, {
      page: query.value.page,
      pageSize: PAGE_SIZE,
    });
    if (outdated) {
      return;
    }
    diary.value = loaded;
    error.value = null;
    unknownLink.value = false;
  } catch (failure) {
    if (outdated) {
      return;
    }
    const apiError = toApiError(failure);
    diary.value = null;
    unknownLink.value = apiError.status === 404;
    error.value = apiError.status === 404 ? null : apiError;
  }
  loading.value = false;
}

// Every load goes through this watcher, so that a newer one always cancels an older one.
watch(query, load, { immediate: true });

function goToPage(page: number): void {
  router.push({ query: mergeQuery(router.currentRoute.value.query, { page }) });
}
</script>

<template>
  <ErrorNotification :error="error" @dismiss="error = null" />

  <div v-if="unknownLink" class="notification">
    <h1 class="title is-4">This link does not work</h1>
    <p>
      Nobody is sharing a diary under this link. It may have been replaced by a new one, or its
      owner may have turned sharing off.
    </p>
  </div>
  <template v-else-if="diary">
    <h1 class="title">{{ diary.ownerName }}&rsquo;s diary</h1>
    <p class="subtitle is-6 has-text-grey">
      {{ diary.entries.totalCount }}
      {{ diary.entries.totalCount === 1 ? 'viewing' : 'viewings' }}, shared by link
    </p>

    <div v-if="diary.entries.items.length" class="table-container">
      <table class="table is-fullwidth is-hoverable">
        <thead>
          <tr>
            <th>Day</th>
            <th colspan="2">Movie</th>
            <th>Rating</th>
            <th class="is-hidden-mobile">Review</th>
          </tr>
        </thead>
        <tbody v-for="group in groups" :key="group.key">
          <tr class="has-background-light">
            <th colspan="5" class="has-text-weight-semibold">{{ group.label }}</th>
          </tr>
          <tr v-for="entry in group.entries" :key="entry.id">
            <td class="is-nowrap">{{ formatDay(entry.watchedOn) }}</td>
            <td style="width: 3.5rem">
              <Poster :url="entry.movie.posterUrl" :title="entry.movie.title" />
            </td>
            <td>
              <span class="has-text-weight-semibold">{{ entry.movie.title }}</span>
              <span v-if="entry.movie.releaseDate" class="has-text-grey">
                ({{ yearOf(entry.movie.releaseDate) }})</span
              >
              <span v-if="entry.isRewatch" class="tag is-light ml-1" title="Rewatch">↻</span>
              <span v-if="entry.liked" class="has-text-danger ml-1" title="Liked">♥</span>
              <div v-if="entry.tags.length" class="tags mb-0">
                <span v-for="tag in entry.tags" :key="tag" class="tag is-light">{{ tag }}</span>
              </div>
            </td>
            <td><Rating :half-stars="entry.rating" /></td>
            <td class="is-hidden-mobile pre-wrap">{{ entry.review }}</td>
          </tr>
        </tbody>
      </table>
    </div>
    <div v-else class="notification">This diary has no entries yet.</div>

    <Pagination
      :page="diary.entries.page"
      :page-size="diary.entries.pageSize"
      :total-count="diary.entries.totalCount"
      @page-change="goToPage"
    />
  </template>
  <progress v-else-if="loading" class="progress is-small is-primary" max="100"></progress>
</template>
