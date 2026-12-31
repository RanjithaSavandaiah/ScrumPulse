import { Component, computed, input } from '@angular/core';
import { FieldTree } from '@angular/forms/signals';

/** The first error of a field, once it has been touched. */
@Component({
  selector: 'app-field-error',
  template: `
    @if (message(); as text) {
      <p class="field-error" role="alert">{{ text }}</p>
    }
  `
})
export class FieldErrorComponent {
  readonly field = input.required<FieldTree<string>>();

  /** For a submit with errors. */
  readonly showImmediately = input(false);

  protected readonly message = computed(() => {
    const field = this.field()();
    const isShown = field.touched() || field.dirty() || this.showImmediately();
    const [error] = field.errors();

    return isShown && error ? (error.message ?? 'This field is not valid.') : null;
  });
}
