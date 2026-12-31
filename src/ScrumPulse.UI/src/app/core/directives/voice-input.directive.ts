import { DestroyRef, Directive, ElementRef, inject, input } from '@angular/core';
import { DictationTarget, VoiceDictationService } from '../services/voice-dictation.service';

/**
 * Makes a text field a target for dictation. Sends an input event, otherwise the form does not notice the
 * text.
 */
@Directive({
  selector: '[voiceInput]',
  host: {
    '(focus)': 'activate()',
    '(blur)': 'deactivate()'
  }
})
export class VoiceInputDirective implements DictationTarget {
  readonly voiceInput = input.required<string>();

  private readonly element =
    inject<ElementRef<HTMLInputElement | HTMLTextAreaElement>>(ElementRef).nativeElement;

  private readonly dictation = inject(VoiceDictationService);

  get label(): string {
    return this.voiceInput();
  }

  constructor() {
    inject(DestroyRef).onDestroy(() => this.dictation.clearTarget(this));
  }

  private isFirstChunk = true;

  protected activate(): void {
    this.isFirstChunk = true;
    this.dictation.setTarget(this);
  }

  protected deactivate(): void {
    // Clicking the microphone blurs the field, so the target has to stay.
  }

  append(text: string): void {
    const existing = this.element.value;
    const separator = this.isFirstChunk && existing.length > 0 && !existing.endsWith(' ') ? ' ' : '';
    this.isFirstChunk = false;
    const updated = `${existing}${separator}${text}`;

    this.element.value = updated;
    this.element.dispatchEvent(new Event('input', { bubbles: true }));

    this.element.selectionStart = this.element.selectionEnd = updated.length;
  }
}
