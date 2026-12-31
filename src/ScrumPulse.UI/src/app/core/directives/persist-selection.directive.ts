import {
  AfterViewChecked,
  AfterViewInit,
  DestroyRef,
  Directive,
  ElementRef,
  PLATFORM_ID,
  effect,
  inject,
  input
} from '@angular/core';
import { isPlatformBrowser } from '@angular/common';
import { choiceStorage } from '../utils/choice-storage';

/**
 * Remembers the choice of a dropdown across reloads:
 * <select [formField]="sprintField" persistSelection="workitems.sprint">
 */
@Directive({
  selector: 'select[persistSelection]'
})
export class PersistSelectionDirective implements AfterViewInit, AfterViewChecked {
  /** Key in local storage, for example "capacity.member". */
  readonly persistSelection = input.required<string>();

  private static readonly KeyPrefix = 'scrumpulse.selection.';

  private readonly selectElement = inject<ElementRef<HTMLSelectElement>>(ElementRef).nativeElement;
  private readonly isBrowser = isPlatformBrowser(inject(PLATFORM_ID));
  private readonly destroyRef = inject(DestroyRef);

  private hasRestored = false;
  private optionObserver?: MutationObserver;

  constructor() {
    this.selectElement.addEventListener('change', this.onSelectionChanged);
    this.destroyRef.onDestroy(() => {
      this.selectElement.removeEventListener('change', this.onSelectionChanged);
    });

    // Another key means another list.
    effect(() => {
      this.persistSelection();
      this.hasRestored = false;
    });
  }

  ngAfterViewInit(): void {
    if (!this.isBrowser) {
      return;
    }

    const storedValue = this.readStoredValue();

    if (storedValue === null) {
      return;
    }

    if (this.tryApply(storedValue)) {
      return;
    }

    // The options often arrive later than the dropdown, so wait for them.
    this.optionObserver = new MutationObserver(() => {
      if (this.tryApply(storedValue)) {
        this.optionObserver?.disconnect();
      }
    });

    this.optionObserver.observe(this.selectElement, { childList: true, subtree: true });

    this.destroyRef.onDestroy(() => this.optionObserver?.disconnect());
  }

  ngAfterViewChecked(): void {
    if (!this.isBrowser || this.hasRestored) {
      return;
    }

    const storedValue = this.readStoredValue();
    if (storedValue !== null && this.tryApply(storedValue)) {
      this.optionObserver?.disconnect();
    }
  }

  /** Returns false while the option is not there yet. Setting an unknown value would empty the dropdown. */
  private tryApply(storedValue: string): boolean {
    if (this.hasRestored) {
      return true;
    }

    const hasMatchingOption = Array.from(this.selectElement.options).some(
      (option) => option.value === storedValue
    );

    if (!hasMatchingOption) {
      return false;
    }

    this.hasRestored = true;

    this.selectElement.value = storedValue;

    // The events of a real choice, for form fields and (change).
    this.selectElement.dispatchEvent(new Event('input', { bubbles: true }));
    this.selectElement.dispatchEvent(new Event('change', { bubbles: true }));

    return true;
  }

  private readonly onSelectionChanged = (): void => {
    if (!this.isBrowser) {
      return;
    }

    this.hasRestored = true;

    try {
      if (this.selectElement.value !== '__join__') {
        choiceStorage().setItem(this.storageKey(), this.selectElement.value);
      }
    } catch {
      // Storage is blocked, the dropdown still works.
    }
  };

  private readStoredValue(): string | null {
    try {
      return choiceStorage().getItem(this.storageKey());
    } catch {
      return null;
    }
  }

  private storageKey(): string {
    return `${PersistSelectionDirective.KeyPrefix}${this.persistSelection()}`;
  }
}
