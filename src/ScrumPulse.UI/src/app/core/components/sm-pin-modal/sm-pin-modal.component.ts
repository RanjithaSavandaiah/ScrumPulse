import { Component, ElementRef, OnDestroy, OnInit, inject, signal, output, viewChild } from '@angular/core';

import { IconComponent } from '../icon/icon.component';
import { ScrumStateService } from '../../services/scrum-state.service';

@Component({
  selector: 'app-sm-pin-modal',
  imports: [IconComponent],
  templateUrl: './sm-pin-modal.component.html',
  styleUrl: './sm-pin-modal.component.css',
  host: { '(window:keydown)': 'handleKeyDown($event)' }
})
export class SmPinModalComponent implements OnInit, OnDestroy {
  private state = inject(ScrumStateService);

  readonly authenticated = output<void>();
  readonly cancelled = output<void>();

  readonly pinInputRef = viewChild.required<ElementRef<HTMLInputElement>>('pinInput');

  readonly pin = signal('');
  readonly errorMessage = signal<string>('');
  readonly isShaking = signal<boolean>(false);
  readonly showDigits = signal<boolean>(false);
  readonly isVerifying = signal<boolean>(false);

  digits = [1, 2, 3, 4, 5, 6, 7, 8, 9];
  private pendingSubmit?: ReturnType<typeof setTimeout>;

  ngOnInit(): void {
    setTimeout(() => {
      this.focusInput();
    }, 100);
  }

  ngOnDestroy(): void {
    clearTimeout(this.pendingSubmit);
  }

  focusInput(): void {
    if (!this.isVerifying()) {
      this.pinInputRef()?.nativeElement?.focus();
    }
  }

  handleKeyDown(event: KeyboardEvent): void {
    if (this.isVerifying()) return;

    if (event.key === 'Escape') {
      this.onCancel();
    } else if (event.key === 'Enter') {
      this.submitPin();
    } else if (event.key >= '0' && event.key <= '9') {
      if (this.pin().length < 4) {
        this.appendDigit(event.key);
      }
    } else if (event.key === 'Backspace') {
      this.backspace();
    }
  }

  appendDigit(digit: number | string): void {
    if (this.isVerifying()) return;

    if (this.pin().length < 4) {
      this.pin.update(pin => pin + digit);
      this.errorMessage.set('');
      this.submitWhenComplete();
    }
  }

  /** Phones send text instead of key presses. */
  onTyped(text: string): void {
    this.pin.set(text.slice(0, 4));
    this.errorMessage.set('');
    this.submitWhenComplete();
  }

  /** A key can arrive twice, as key press and as text. */
  private submitWhenComplete(): void {
    clearTimeout(this.pendingSubmit);
    if (this.pin().length === 4) {
      this.pendingSubmit = setTimeout(() => this.submitPin(), 120);
    }
  }

  backspace(): void {
    if (this.isVerifying()) return;

    if (this.pin().length > 0) {
      this.pin.update(pin => pin.slice(0, -1));
      this.errorMessage.set('');
    }
  }

  clear(): void {
    if (this.isVerifying()) return;

    this.pin.set('');
    this.errorMessage.set('');
  }

  submitPin(): void {
    clearTimeout(this.pendingSubmit);
    if (this.isVerifying()) return;

    if (this.pin().length < 4) {
      this.triggerError('Please enter your 4-digit Scrum Master PIN.');
      return;
    }

    this.isVerifying.set(true);
    this.state.verifyAndUnlockSm(this.pin()).subscribe({
      next: (success) => {
        this.isVerifying.set(false);
        if (success) {
          this.authenticated.emit();
        } else {
          this.triggerError('That PIN is not correct.');
          this.pin.set('');
        }
      },
      // The PIN was not checked, so it can be sent again.
      error: (failure: Error) => {
        this.isVerifying.set(false);
        this.triggerError(failure.message);
      }
    });
  }

  private triggerError(message: string): void {
    this.errorMessage.set(message);
    this.isShaking.set(true);
    setTimeout(() => this.isShaking.set(false), 500);
  }

  onCancel(): void {
    if (this.isVerifying()) return;
    this.cancelled.emit();
  }
}
