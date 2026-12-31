import { DestroyRef, computed, inject, signal, Service } from '@angular/core';

/** Not in the DOM types of TypeScript. */
interface SpeechRecognitionLike {
  continuous: boolean;
  interimResults: boolean;
  lang: string;
  maxAlternatives: number;
  start(): void;
  stop(): void;
  abort(): void;
  onresult: ((event: SpeechRecognitionResultEventLike) => void) | null;
  onerror: ((event: { error: string }) => void) | null;
  onend: (() => void) | null;
}

interface SpeechRecognitionResultEventLike {
  readonly resultIndex: number;
  readonly results: ArrayLike<{
    readonly isFinal: boolean;
    readonly length: number;
    readonly [index: number]: { readonly transcript: string };
  }>;
}

type SpeechRecognitionConstructor = new () => SpeechRecognitionLike;

/**
 * Speech recognition of the browser. Chrome sends the audio to Google, so it is only used for the voice of the
 * user.
 */
@Service()
export class LiveSpeechRecognitionService {
  /** Chrome stops after a pause, so recognition is restarted until it has been silent for this long. */
  private static readonly SilenceTimeoutMs = 60_000;

  private recogniser: SpeechRecognitionLike | null = null;
  private lastResultAtMs = 0;

  /** Whether the user stopped it, or the browser did. */
  private isStopping = false;

  private readonly listeningSignal = signal(false);
  private readonly errorMessageSignal = signal<string | null>(null);
  private readonly interimTextSignal = signal('');

  readonly isListening = this.listeningSignal.asReadonly();
  readonly errorMessage = this.errorMessageSignal.asReadonly();

  /** Not final yet, so it is shown in the bar and not in the field. */
  readonly interimText = this.interimTextSignal.asReadonly();

  private onFinalText: ((text: string) => void) | null = null;

  readonly isSupported = computed(() => LiveSpeechRecognitionService.resolveConstructor() !== null);

  constructor() {
    inject(DestroyRef).onDestroy(() => this.release());
  }

  /** @param onFinalText Gets text that no longer changes. */
  start(onFinalText: (text: string) => void): boolean {
    const RecogniserConstructor = LiveSpeechRecognitionService.resolveConstructor();

    if (!RecogniserConstructor) {
      return false;
    }

    if (this.listeningSignal()) {
      return true;
    }

    this.onFinalText = onFinalText;
    this.errorMessageSignal.set(null);
    this.isStopping = false;
    this.lastResultAtMs = Date.now();

    const recogniser = new RecogniserConstructor();

    recogniser.continuous = true;
    recogniser.interimResults = true;
    recogniser.maxAlternatives = 1;
    recogniser.lang = LiveSpeechRecognitionService.resolveLanguage();

    recogniser.onresult = (event) => this.handleResult(event);
    recogniser.onerror = (event) => this.handleError(event.error);
    recogniser.onend = () => this.handleEnd();

    this.recogniser = recogniser;

    try {
      recogniser.start();
    } catch {
      // Already running.
      return true;
    }

    this.listeningSignal.set(true);

    return true;
  }

  stop(): void {
    this.isStopping = true;
    this.release();
  }

  reportPermissionDenied(): void {
    this.errorMessageSignal.set(
      'Microphone access was refused. Allow it in the browser address bar to dictate.'
    );
    this.isStopping = true;
    this.release();
  }

  private handleResult(event: SpeechRecognitionResultEventLike): void {
    this.lastResultAtMs = Date.now();

    let interim = '';

    // Earlier results were delivered before.
    for (let index = event.resultIndex; index < event.results.length; index += 1) {
      const result = event.results[index];
      const transcript = result[0]?.transcript ?? '';

      if (result.isFinal) {
        const committed = transcript.trim();

        if (committed) {
          this.onFinalText?.(committed);
        }
      } else {
        interim += transcript;
      }
    }

    this.interimTextSignal.set(interim.trim());
  }

  private handleError(error: string): void {
    // A pause is not an error, handleEnd restarts it.
    if (error === 'no-speech' || error === 'aborted') {
      return;
    }

    this.errorMessageSignal.set(
      error === 'not-allowed' || error === 'service-not-allowed'
        ? 'Microphone access was refused. Allow it in the browser address bar to dictate.'
        : 'Speech recognition stopped unexpectedly. The text so far has been kept.'
    );

    this.isStopping = true;
    this.release();
  }

  private handleEnd(): void {
    if (this.isStopping || !this.recogniser) {
      this.listeningSignal.set(false);
      return;
    }

    const silentForMs = Date.now() - this.lastResultAtMs;

    if (silentForMs >= LiveSpeechRecognitionService.SilenceTimeoutMs) {
      this.release();
      return;
    }

    try {
      this.recogniser.start();
    } catch {
      this.release();
    }
  }

  private release(): void {
    const recogniser = this.recogniser;

    if (recogniser) {
      recogniser.onresult = null;
      recogniser.onerror = null;
      recogniser.onend = null;

      try {
        recogniser.abort();
      } catch {
        // Already stopped.
      }

      this.recogniser = null;
    }

    this.listeningSignal.set(false);
    this.interimTextSignal.set('');
  }

  private static resolveConstructor(): SpeechRecognitionConstructor | null {
    if (typeof window === 'undefined') {
      return null;
    }

    const candidate = window as unknown as {
      SpeechRecognition?: SpeechRecognitionConstructor;
      webkitSpeechRecognition?: SpeechRecognitionConstructor;
    };

    return candidate.SpeechRecognition ?? candidate.webkitSpeechRecognition ?? null;
  }

  private static resolveLanguage(): string {
    return typeof navigator !== 'undefined' && navigator.language ? navigator.language : 'en-US';
  }
}
