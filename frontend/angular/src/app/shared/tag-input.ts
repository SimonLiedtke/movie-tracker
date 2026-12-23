import { Component, computed, input, output, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { completeTag, suggestTags } from './tags';

/**
 * The text field for tags separated by commas. While typing, it suggests existing tags, so that the
 * same tag is not added again with a slightly different name.
 */
@Component({
  selector: 'app-tag-input',
  imports: [ReactiveFormsModule],
  template: `
    <div class="dropdown is-block" [class.is-active]="suggestions().length > 0">
      <div class="dropdown-trigger">
        <input
          class="input"
          type="text"
          role="combobox"
          autocomplete="off"
          aria-autocomplete="list"
          [placeholder]="placeholder()"
          [attr.aria-label]="label() ?? null"
          [class.is-small]="small()"
          [id]="inputId()"
          [attr.aria-expanded]="suggestions().length > 0"
          [attr.aria-controls]="inputId() + '-suggestions'"
          [attr.aria-activedescendant]="
            highlighted() < 0 ? null : inputId() + '-option-' + highlighted()
          "
          [formControl]="control()"
          [class.is-danger]="invalid()"
          (focus)="open()"
          (input)="open()"
          (blur)="close()"
          (keydown)="onKey($event)"
        />
      </div>
      <div class="dropdown-menu" [id]="inputId() + '-suggestions'">
        <div
          class="dropdown-content"
          role="listbox"
          aria-label="Existing tags"
          style="max-height: 15rem; overflow-y: auto"
        >
          @for (tag of suggestions(); track tag; let i = $index) {
            <a
              class="dropdown-item"
              role="option"
              [id]="inputId() + '-option-' + i"
              [class.is-active]="i === highlighted()"
              [attr.aria-selected]="i === highlighted()"
              (mousedown)="$event.preventDefault()"
              (click)="pick(tag)"
            >
              {{ tag }}
            </a>
          }
        </div>
      </div>
    </div>
  `,
})
export class TagInput {
  readonly control = input.required<FormControl<string>>();
  /** Every tag there is, to suggest from. */
  readonly known = input.required<readonly string[]>();
  readonly inputId = input.required<string>();
  readonly invalid = input(false);
  readonly placeholder = input('e.g. cinema, date night');
  /** The name of the field, if it has no visible label. */
  readonly label = input<string>();
  readonly small = input(false);
  /** Escape was pressed while there were no suggestions to close. */
  readonly cancelled = output<void>();

  /** The text of the field while suggestions are wanted, null otherwise. */
  private readonly text = signal<string | null>(null);
  protected readonly highlighted = signal(-1);
  protected readonly suggestions = computed(() => {
    const text = this.text();
    return text === null ? [] : suggestTags(text, this.known());
  });

  protected open(): void {
    this.text.set(this.control().value);
    this.highlighted.set(-1);
  }

  protected close(): void {
    this.text.set(null);
    this.highlighted.set(-1);
  }

  protected pick(tag: string): void {
    const control = this.control();
    control.setValue(completeTag(control.value, tag));
    control.markAsDirty();
    this.open();
  }

  protected onKey(event: KeyboardEvent): void {
    const count = this.suggestions().length;
    if (!count) {
      if (event.key === 'Escape') {
        this.cancelled.emit();
      }
      return;
    }
    const current = this.highlighted();
    if (event.key === 'ArrowDown') {
      this.highlighted.set((current + 1) % count);
    } else if (event.key === 'ArrowUp') {
      this.highlighted.set(current <= 0 ? count - 1 : current - 1);
    } else if (event.key === 'Enter' && current >= 0) {
      this.pick(this.suggestions()[current]);
    } else if (event.key === 'Escape') {
      this.close();
    } else {
      // Enter without a highlighted suggestion saves the form, as usual.
      return;
    }
    event.preventDefault();
  }
}
