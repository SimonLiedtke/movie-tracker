<script setup lang="ts">
import { computed, ref } from 'vue';
import { completeTag, suggestTags } from './tags';

/**
 * The text field for tags separated by commas. While typing, it suggests existing tags, so that the
 * same tag is not added again with a slightly different name.
 */
// Attributes such as the placeholder or a label are those of the field, not of the dropdown.
defineOptions({ inheritAttrs: false });

const props = defineProps<{
  /** Every tag there is, to suggest from. */
  known: readonly string[];
  inputId: string;
  invalid: boolean;
}>();
const text = defineModel<string>({ required: true });
const emit = defineEmits<{
  touched: [];
  /** Escape was pressed while there were no suggestions to close. */
  cancel: [];
}>();

const focused = ref(false);
const highlighted = ref(-1);
const suggestions = computed(() => (focused.value ? suggestTags(text.value, props.known) : []));

function open(): void {
  focused.value = true;
  highlighted.value = -1;
}

function close(): void {
  focused.value = false;
  highlighted.value = -1;
}

function onInput(): void {
  open();
  emit('touched');
}

function onBlur(): void {
  close();
  emit('touched');
}

function pick(tag: string): void {
  text.value = completeTag(text.value, tag);
  highlighted.value = -1;
  emit('touched');
}

function onKey(event: KeyboardEvent): void {
  const count = suggestions.value.length;
  if (!count) {
    if (event.key === 'Escape') {
      emit('cancel');
    }
    return;
  }
  const current = highlighted.value;
  if (event.key === 'ArrowDown') {
    highlighted.value = (current + 1) % count;
  } else if (event.key === 'ArrowUp') {
    highlighted.value = current <= 0 ? count - 1 : current - 1;
  } else if (event.key === 'Enter' && current >= 0) {
    pick(suggestions.value[current]!);
  } else if (event.key === 'Escape') {
    close();
  } else {
    // Enter without a highlighted suggestion saves the form, as usual.
    return;
  }
  event.preventDefault();
}
</script>

<template>
  <div class="dropdown is-block" :class="{ 'is-active': suggestions.length > 0 }">
    <div class="dropdown-trigger">
      <input
        :id="inputId"
        v-model="text"
        class="input"
        type="text"
        role="combobox"
        autocomplete="off"
        aria-autocomplete="list"
        placeholder="e.g. cinema, date night"
        v-bind="$attrs"
        :aria-expanded="suggestions.length > 0"
        :aria-controls="`${inputId}-suggestions`"
        :aria-activedescendant="highlighted < 0 ? undefined : `${inputId}-option-${highlighted}`"
        :class="{ 'is-danger': invalid }"
        @focus="open"
        @input="onInput"
        @blur="onBlur"
        @keydown="onKey"
      />
    </div>
    <div :id="`${inputId}-suggestions`" class="dropdown-menu">
      <div
        class="dropdown-content"
        role="listbox"
        aria-label="Existing tags"
        style="max-height: 15rem; overflow-y: auto"
      >
        <a
          v-for="(tag, i) in suggestions"
          :id="`${inputId}-option-${i}`"
          :key="tag"
          class="dropdown-item"
          role="option"
          :class="{ 'is-active': i === highlighted }"
          :aria-selected="i === highlighted"
          @mousedown.prevent
          @click="pick(tag)"
        >
          {{ tag }}
        </a>
      </div>
    </div>
  </div>
</template>
