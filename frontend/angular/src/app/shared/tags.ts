import { Component, computed, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TagMatch } from '../core/api/models';

/** The server accepts at most this many different tags per entry, each at most this long. */
export const MAX_TAGS = 20;
export const MAX_TAG_LENGTH = 50;

/**
 * Splits the text of a tags field ("horror, date night") into tags. Blank ones are left out; the server
 * stores tags trimmed, in lower case and without duplicates.
 */
export function parseTags(text: string): string[] {
  return text
    .split(',')
    .map((tag) => tag.trim())
    .filter((tag) => tag !== '');
}

/** The tags of the filter in a URL, in their stored form, so that they match those of the server. */
export function filterTags(values: readonly string[]): string[] | undefined {
  const tags = values
    .map((tag) => tag.trim().replace(/\s+/g, ' ').toLowerCase())
    .filter((tag) => tag !== '');
  return tags.length ? [...new Set(tags)].sort() : undefined;
}

/** The tags as the text of a tags field. */
export function formatTags(tags: readonly string[]): string {
  return tags.join(', ');
}

/** Why the text of a tags field is refused, or null if it is fine. Mirrors the server's rules. */
export function tagsError(text: string): string | null {
  const tags = parseTags(text);
  if (tags.some((tag) => tag.length > MAX_TAG_LENGTH)) {
    return `A tag can have at most ${MAX_TAG_LENGTH} characters.`;
  }
  const different = new Set(tags.map((tag) => tag.toLowerCase().replace(/\s+/g, ' ')));
  if (different.size > MAX_TAGS) {
    return `At most ${MAX_TAGS} different tags are allowed.`;
  }
  return null;
}

/** The tags of an entry. Each one links to the page of the route, listing everything with this tag. */
@Component({
  selector: 'app-tags',
  imports: [RouterLink],
  template: `@if (tags().length) {
    <div class="tags mb-0">
      @for (tag of tags(); track tag) {
        <a
          class="tag"
          [class.is-info]="active()?.includes(tag)"
          [class.is-light]="!active()?.includes(tag)"
          [routerLink]="route()"
          [queryParams]="{ tag: tag, page: null }"
          queryParamsHandling="merge"
          [attr.title]="'Show everything tagged ' + tag"
        >
          {{ tag }}
        </a>
      }
    </div>
  }`,
})
export class Tags {
  readonly tags = input.required<readonly string[]>();
  /** The route of the list that the tags filter, e.g. "/diary". */
  readonly route = input.required<string>();
  /** The tags the list is filtered by now, if any. */
  readonly active = input<readonly string[]>();
}

const TAG_MATCH_OPTIONS: { value: TagMatch; label: string }[] = [
  { value: 'any', label: 'Any of them' },
  { value: 'all', label: 'All of them' },
];

/**
 * The tag filter of a list: every tag there is, each of which can be selected or deselected, and
 * whether the list shows what has any or all of the selected ones.
 */
@Component({
  selector: 'app-tag-filter',
  // The element itself is the field, so that it keeps its distance to what follows.
  host: { class: 'field is-block' },
  template: `<span class="label" id="tag-filter-label">Tags</span>
    @if (options().length) {
      <div class="buttons are-small mb-0" role="group" aria-labelledby="tag-filter-label">
        @for (tag of options(); track tag) {
          <button
            type="button"
            class="button"
            [class.is-link]="selected().includes(tag)"
            [attr.aria-pressed]="selected().includes(tag)"
            (click)="toggle(tag)"
          >
            {{ tag }}
          </button>
        }
      </div>
      <div class="is-flex is-flex-wrap-wrap is-align-items-center mt-2">
        <span class="mr-3" id="tag-match-label">Show {{ items() }} with</span>
        <div
          class="buttons has-addons are-small mb-0"
          role="group"
          aria-labelledby="tag-match-label"
        >
          @for (option of matchOptions; track option.value) {
            <button
              type="button"
              class="button mb-0"
              [class.is-link]="match() === option.value"
              [class.is-selected]="match() === option.value"
              [attr.aria-pressed]="match() === option.value"
              (click)="matchChange.emit(option.value)"
            >
              {{ option.label }}
            </button>
          }
        </div>
      </div>
    } @else {
      <p class="is-size-7 has-text-grey">No tags yet.</p>
    }`,
})
export class TagFilter {
  /** The tags to choose from. */
  readonly tags = input.required<readonly string[]>();
  readonly selected = input.required<readonly string[]>();
  readonly selectedChange = output<string[]>();
  readonly match = input.required<TagMatch>();
  readonly matchChange = output<TagMatch>();
  /** What the list shows, e.g. "movies". */
  readonly items = input.required<string>();

  protected readonly matchOptions = TAG_MATCH_OPTIONS;

  /** A selected tag is offered even if nothing has it (any more), so that it can be deselected. */
  protected readonly options = computed(() =>
    [...new Set([...this.tags(), ...this.selected()])].sort(),
  );

  protected toggle(tag: string): void {
    const selected = this.selected();
    this.selectedChange.emit(
      selected.includes(tag) ? selected.filter((t) => t !== tag) : [...selected, tag].sort(),
    );
  }
}

/** A tag as the server stores it. */
const normalize = (tag: string) => tag.trim().replace(/\s+/g, ' ').toLowerCase();

/**
 * The existing tags that could complete the last tag in the text of a tags field: those containing
 * what is typed, the ones starting with it first. Tags that are already in the field are left out.
 */
export function suggestTags(text: string, known: readonly string[]): string[] {
  const parts = text.split(',');
  const typed = normalize(parts.pop()!);
  const entered = new Set(parts.map(normalize));
  const matches = known.filter((tag) => !entered.has(tag) && tag !== typed && tag.includes(typed));
  return [
    ...matches.filter((tag) => tag.startsWith(typed)),
    ...matches.filter((tag) => !tag.startsWith(typed)),
  ];
}

/** The text of a tags field with its last tag replaced by the picked one, ready for the next. */
export function completeTag(text: string, tag: string): string {
  const before = text.split(',').slice(0, -1);
  return (
    formatTags([...before.map((part) => part.trim()).filter((part) => part !== ''), tag]) + ', '
  );
}
