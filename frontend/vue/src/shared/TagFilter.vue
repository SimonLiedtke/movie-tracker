<script setup lang="ts">
import { computed } from 'vue';
import type { TagMatch } from '../core/api/models';

const MATCH_OPTIONS: { value: TagMatch; label: string }[] = [
  { value: 'any', label: 'Any of them' },
  { value: 'all', label: 'All of them' },
];

/**
 * The tag filter of a list: every tag there is, each of which can be selected or deselected, and
 * whether the list shows what has any or all of the selected ones.
 */
const props = defineProps<{
  /** The tags to choose from. */
  tags: readonly string[];
  selected: readonly string[];
  match: TagMatch;
  /** What the list shows, e.g. "movies". */
  items: string;
}>();

const emit = defineEmits<{ change: [selected: string[]]; matchChange: [match: TagMatch] }>();

/** A selected tag is offered even if nothing has it (any more), so that it can be deselected. */
const options = computed(() => [...new Set([...props.tags, ...props.selected])].sort());

function toggle(tag: string): void {
  const selected = props.selected;
  emit(
    'change',
    selected.includes(tag) ? selected.filter((t) => t !== tag) : [...selected, tag].sort(),
  );
}
</script>

<template>
  <div class="field">
    <span class="label" id="tag-filter-label">Tags</span>
    <div
      v-if="options.length"
      class="buttons are-small mb-0"
      role="group"
      aria-labelledby="tag-filter-label"
    >
      <button
        v-for="tag in options"
        :key="tag"
        type="button"
        class="button"
        :class="{ 'is-link': selected.includes(tag) }"
        :aria-pressed="selected.includes(tag)"
        @click="toggle(tag)"
      >
        {{ tag }}
      </button>
    </div>
    <p v-else class="is-size-7 has-text-grey">No tags yet.</p>
    <div v-if="options.length" class="is-flex is-flex-wrap-wrap is-align-items-center mt-2">
      <span class="mr-3" id="tag-match-label">Show {{ items }} with</span>
      <div class="buttons has-addons are-small mb-0" role="group" aria-labelledby="tag-match-label">
        <button
          v-for="option in MATCH_OPTIONS"
          :key="option.value"
          type="button"
          class="button mb-0"
          :class="{ 'is-link is-selected': match === option.value }"
          :aria-pressed="match === option.value"
          @click="emit('matchChange', option.value)"
        >
          {{ option.label }}
        </button>
      </div>
    </div>
  </div>
</template>
