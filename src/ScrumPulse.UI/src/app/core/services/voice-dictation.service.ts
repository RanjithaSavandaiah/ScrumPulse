import { DestroyRef, computed, inject, signal, Service } from '@angular/core';
import { TypewriterQueue } from '../utils/typewriter-queue';
import { LiveSpeechRecognitionService } from './live-speech-recognition.service';
import { MeetingAudioCaptureService } from './meeting-audio-capture.service';

export interface DictationTarget {
  readonly label: string;
  append(text: string): void;
}

export type DictationSource = 'microphone' | 'meeting';

/**
 * Types speech into the active field. Dictation uses the browser, meetings are recorded and transcribed by the
 * server.
 */
@Service()
export class VoiceDictationService {
  private static readonly TranscriptPollMs = 500;

  private readonly capture = inject(MeetingAudioCaptureService);
  private readonly liveRecognition = inject(LiveSpeechRecognitionService);

  private readonly activeTarget = signal<DictationTarget | null>(null);

  private deliveredLength = 0;

  private transcriptPollHandle: ReturnType<typeof setInterval> | null = null;

  private readonly sourceSignal = signal<DictationSource>('microphone');
  private readonly usingLiveRecognition = signal(false);

  // Looks up the field when the text arrives, the focus may have moved.
  private readonly typewriter = new TypewriterQueue((slice) => this.activeTarget()?.append(slice));

  readonly source = this.sourceSignal.asReadonly();

  readonly isCapturing = computed(() => this.liveRecognition.isListening() || this.capture.isCapturing());

  readonly isTranscribing = computed(() => this.capture.isTranscribing());

  readonly errorMessage = computed(() => this.liveRecognition.errorMessage() ?? this.capture.errorMessage());

  readonly transcript = this.capture.transcript;

  readonly interimText = this.liveRecognition.interimText;

  readonly targetLabel = computed(() => this.activeTarget()?.label ?? null);

  readonly hasTarget = computed(() => this.activeTarget() !== null);

  readonly isSupported = computed(() => this.liveRecognition.isSupported() || this.capture.isSupported);

  constructor() {
    inject(DestroyRef).onDestroy(() => {
      this.stopTranscriptPoll();
      this.typewriter.dispose();
    });
  }

  setTarget(target: DictationTarget): void {
    this.activeTarget.set(target);
  }

  /** Ignores fields that are no longer the target. */
  clearTarget(target: DictationTarget): void {
    if (this.activeTarget() === target) {
      this.activeTarget.set(null);
    }
  }

  async startDictation(): Promise<void> {
    this.sourceSignal.set('microphone');

    // Asks for permission first, recognition does not always do that.
    if (typeof navigator !== 'undefined' && navigator.mediaDevices?.getUserMedia) {
      try {
        const permStatus = await navigator.permissions?.query?.({ name: 'microphone' as PermissionName }).catch(() => null);
        if (permStatus?.state !== 'granted') {
          const stream = await navigator.mediaDevices.getUserMedia({ audio: true });
          stream.getTracks().forEach((track) => track.stop());
        }
      } catch (error: unknown) {
        const errorName = (error as { name?: string })?.name;
        if (errorName === 'NotAllowedError' || errorName === 'PermissionDeniedError') {
          this.liveRecognition.reportPermissionDenied();
          return;
        }
      }
    }

    if (this.liveRecognition.start((phrase) => this.queueForTyping(`${phrase} `))) {
      this.usingLiveRecognition.set(true);
      return;
    }

    this.usingLiveRecognition.set(false);
    this.deliveredLength = 0;
    await this.capture.start({ includeSystemAudio: false });
    this.watchRecordedTranscript();
  }

  async startMeetingCapture(): Promise<void> {
    this.sourceSignal.set('meeting');
    this.usingLiveRecognition.set(false);
    this.deliveredLength = 0;
    await this.capture.start({ includeSystemAudio: true });
    this.watchRecordedTranscript();
  }

  stop(): void {
    this.liveRecognition.stop();
    this.usingLiveRecognition.set(false);
    this.capture.stop();
    this.stopTranscriptPoll();
    this.collectRecordedText();

    // Show the rest at once.
    this.typewriter.flush();
  }

  reset(): void {
    this.stop();
    this.capture.reset();
    this.deliveredLength = 0;
  }

  /** Only queues the new part of the transcript. */
  private watchRecordedTranscript(): void {
    this.stopTranscriptPoll();

    this.transcriptPollHandle = setInterval(() => {
      this.collectRecordedText();

      if (!this.capture.isCapturing() && !this.capture.isTranscribing()) {
        this.stopTranscriptPoll();
      }
    }, VoiceDictationService.TranscriptPollMs);
  }

  private stopTranscriptPoll(): void {
    if (this.transcriptPollHandle !== null) {
      clearInterval(this.transcriptPollHandle);
      this.transcriptPollHandle = null;
    }
  }

  private collectRecordedText(): void {
    const fullTranscript = this.transcript();

    if (fullTranscript.length <= this.deliveredLength) {
      return;
    }

    const newText = fullTranscript.slice(this.deliveredLength).trim();
    this.deliveredLength = fullTranscript.length;

    if (newText) {
      this.queueForTyping(`${newText} `);
    }
  }

  private queueForTyping(text: string): void {
    if (this.activeTarget()) {
      this.typewriter.enqueue(text);
    }
  }
}
