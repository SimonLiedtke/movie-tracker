<script setup lang="ts">
import { computed, ref } from 'vue';
import { useApi } from '../../core/api/api';
import { toApiError, type ApiError } from '../../core/api/api-error';
import type { DiaryShare } from '../../core/api/models';
import { formatDateTime } from '../../shared/dates';
import ErrorNotification from '../../shared/ErrorNotification.vue';

const api = useApi();

/** The share, or null while the diary has never been shared. */
const share = ref<DiaryShare | null>(null);
const loading = ref(true);
const saving = ref(false);
const copied = ref(false);
const error = ref<ApiError | null>(null);

/** The link to hand out, or null while the diary has never been shared. */
const shareUrl = computed(() =>
  share.value ? `${location.origin}/shared/diary/${share.value.token}` : null,
);

async function load(): Promise<void> {
  try {
    share.value = await api.diaryShare.get();
  } catch (failure) {
    const apiError = toApiError(failure);
    // 404 only means that the diary has never been shared, which is the normal starting point.
    if (apiError.status === 404) {
      share.value = null;
    } else {
      error.value = apiError;
    }
  }
  loading.value = false;
}
load();

async function save(request: Promise<DiaryShare>): Promise<void> {
  saving.value = true;
  copied.value = false;
  try {
    share.value = await request;
    error.value = null;
  } catch (failure) {
    error.value = toApiError(failure);
  }
  saving.value = false;
}

function setEnabled(isEnabled: boolean): void {
  void save(api.diaryShare.setEnabled(isEnabled));
}

function regenerate(): void {
  if (
    !confirm(
      'Replace the link with a new one? Everybody who has the current link loses access to your diary.',
    )
  ) {
    return;
  }
  void save(api.diaryShare.regenerate());
}

async function copy(): Promise<void> {
  const url = shareUrl.value;
  if (!url) {
    return;
  }

  try {
    await navigator.clipboard.writeText(url);
    copied.value = true;
    setTimeout(() => (copied.value = false), 2000);
  } catch {
    // No clipboard permission (or no clipboard at all): the link is in the field, ready to be copied by hand.
    copied.value = false;
  }
}
</script>

<template>
  <div class="level is-mobile">
    <div class="level-left">
      <h1 class="title level-item">Share your diary</h1>
    </div>
    <div class="level-right">
      <RouterLink class="button is-light level-item" to="/diary">Back to the diary</RouterLink>
    </div>
  </div>

  <ErrorNotification :error="error" @dismiss="error = null" />

  <progress v-if="loading" class="progress is-small is-primary" max="100"></progress>
  <div v-else class="box">
    <template v-if="share">
      <div class="field">
        <label class="label" for="share-url">Your share link</label>
        <div class="field has-addons">
          <div class="control is-expanded">
            <input
              id="share-url"
              class="input"
              type="text"
              readonly
              :value="shareUrl"
              @focus="($event.target as HTMLInputElement).select()"
            />
          </div>
          <div class="control">
            <button class="button is-primary" :disabled="!share.isEnabled" @click="copy">
              {{ copied ? 'Copied' : 'Copy' }}
            </button>
          </div>
        </div>
        <p class="help">
          <template v-if="share.isEnabled">
            Anybody with this link can read your whole diary without signing in. They see nothing
            else of your account, and cannot change anything.
          </template>
          <template v-else>
            Sharing is off: this link does not work at the moment. Turning it on again hands out the
            same link.
          </template>
        </p>
      </div>

      <div class="buttons">
        <button
          v-if="share.isEnabled"
          class="button is-warning"
          :disabled="saving"
          @click="setEnabled(false)"
        >
          Turn sharing off
        </button>
        <button v-else class="button is-primary" :disabled="saving" @click="setEnabled(true)">
          Turn sharing on
        </button>
        <button class="button is-danger is-outlined" :disabled="saving" @click="regenerate">
          New link
        </button>
      </div>
      <p class="help has-text-grey">
        <strong>New link</strong> replaces the link, so everybody who has the current one loses
        access. Shared since {{ formatDateTime(share.createdAt) }}.
      </p>
    </template>
    <template v-else>
      <p class="mb-4">
        Your diary is private. Sharing it creates a link that lets anybody who has it read your
        whole diary without signing in &mdash; your watchlist, your movies and your activity log
        stay private, and nothing can be changed through the link.
      </p>
      <button class="button is-primary" :disabled="saving" @click="setEnabled(true)">
        Create a share link
      </button>
    </template>
  </div>
</template>
