<script setup lang="ts">
import { computed } from 'vue';

/** The tag filter of a list: every tag there is, each of which can be selected or deselected. */
const props = defineProps<{
  /** The tags to choose from. */
  tags: readonly string[];
  selected: readonly string[];
}>();

const emit = defineEmits<{ change: [selected: string[]] }>();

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
  </div>
</template>
