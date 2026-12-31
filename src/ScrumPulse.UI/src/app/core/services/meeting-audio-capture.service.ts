import { HttpClient } from '@angular/common/http';
import { DestroyRef, computed, inject, signal, Service } from '@angular/core';
import { firstValueFrom, Observable } from 'rxjs';

export type CaptureStatus = 'idle' | 'capturing' | 'stopped' | 'error';

interface AudioChunkTranscriptResponse {
  text: string;
}

/**
 * Records the audio of a meeting and has the server transcribe it in chunks. SpeechRecognition only hears the
 * microphone.
 */
export interface StandupScribeStatus {
  transcriptionAvailable: boolean;
  draftingAvailable: boolean;
}

@Service()
export class MeetingAudioCaptureService {
  /** Shorter chunks cut words in half, longer ones make the text appear later. */
  private static readonly ChunkDurationMs = 15_000;

  private readonly httpClient = inject(HttpClient);

  private mediaRecorder: MediaRecorder | null = null;
  private capturedStream: MediaStream | null = null;
  private microphoneStream: MediaStream | null = null;
  private mixingContext: AudioContext | null = null;

  private readonly microphoneIncluded = signal(false);
  readonly isMicrophoneIncluded = this.microphoneIncluded.asReadonly();

  private readonly transcriptSegments = signal<string[]>([]);
  private readonly statusSignal = signal<CaptureStatus>('idle');
  private readonly errorMessageSignal = signal<string | null>(null);
  private readonly pendingChunkCount = signal(0);

  readonly status = this.statusSignal.asReadonly();
  readonly errorMessage = this.errorMessageSignal.asReadonly();
  readonly isCapturing = computed(() => this.statusSignal() === 'capturing');

  readonly isTranscribing = computed(() => this.pendingChunkCount() > 0);

  readonly transcript = computed(() => this.transcriptSegments().join(' ').trim());

  readonly isSupported =
    typeof navigator !== 'undefined' && typeof navigator.mediaDevices?.getDisplayMedia === 'function';

  constructor() {
    inject(DestroyRef).onDestroy(() => this.releaseCapture());
  }

  async start(options: { includeSystemAudio?: boolean } = {}): Promise<void> {
    if (this.isCapturing()) {
      return;
    }

    // Do not record when the server cannot transcribe it.
    if (!(await this.isTranscriptionAvailable())) {
      this.failWith(
        'Recording is unavailable because no transcription provider is set up. Type the update instead.'
      );
      return;
    }

    // Dictation only needs the microphone.
    if (options.includeSystemAudio === false) {
      await this.startMicrophoneOnly();
      return;
    }

    if (!this.isSupported) {
      this.failWith('This browser cannot capture meeting audio. Chrome and Edge can, or you can paste the transcript.');
      return;
    }

    let stream: MediaStream;

    try {
      // Chrome only offers "share system audio" together with video.
      stream = await navigator.mediaDevices.getDisplayMedia({ video: true, audio: true });
    } catch {
      // Cancelled by the user.
      this.statusSignal.set('idle');
      return;
    }

    // Happens when a window is shared, browsers only capture audio of tabs and screens.
    if (stream.getAudioTracks().length === 0) {
      this.stopStreamTracks(stream);
      this.failWith(
        'No audio was shared, so only the picture was captured. Share again and choose "Entire Screen", ' +
          'then tick "Also share system audio". Sharing a single window cannot capture sound.'
      );
      return;
    }

    // The picture is not needed.
    for (const videoTrack of stream.getVideoTracks()) {
      videoTrack.stop();
      stream.removeTrack(videoTrack);
    }

    this.capturedStream = stream;
    this.errorMessageSignal.set(null);

    // Sharing was stopped in the bar of the browser.
    stream.getAudioTracks()[0].addEventListener('ended', () => this.stop());

    // System audio does not contain the own voice.
    const recordedStream = await this.mixInMicrophone(stream);

    const recorder = new MediaRecorder(recordedStream, { mimeType: this.resolveSupportedMimeType() });
    recorder.ondataavailable = (event) => void this.transcribeChunk(event.data);
    recorder.onerror = () => this.failWith('Recording stopped unexpectedly. The transcript so far has been kept.');

    this.mediaRecorder = recorder;
    recorder.start(MeetingAudioCaptureService.ChunkDurationMs);
    this.statusSignal.set('capturing');
  }

  getScribeStatus(): Observable<StandupScribeStatus> {
    return this.httpClient.get<StandupScribeStatus>('/api/standup-scribe/status');
  }

  private async isTranscriptionAvailable(): Promise<boolean> {
    try {
      return (await firstValueFrom(this.getScribeStatus())).transcriptionAvailable === true;
    } catch {
      return false;
    }
  }

  private async startMicrophoneOnly(): Promise<void> {
    let microphoneStream: MediaStream;

    try {
      microphoneStream = await navigator.mediaDevices.getUserMedia({
        audio: { echoCancellation: true, noiseSuppression: true, autoGainControl: true }
      });
    } catch {
      this.failWith(
        'Microphone access was refused. Allow it in the browser address bar to dictate.'
      );
      return;
    }

    this.capturedStream = microphoneStream;
    this.microphoneStream = microphoneStream;
    this.microphoneIncluded.set(true);
    this.errorMessageSignal.set(null);

    const recorder = new MediaRecorder(microphoneStream, { mimeType: this.resolveSupportedMimeType() });
    recorder.ondataavailable = (event) => void this.transcribeChunk(event.data);
    recorder.onerror = () => this.failWith('Recording stopped unexpectedly. The text so far has been kept.');

    this.mediaRecorder = recorder;
    recorder.start(MeetingAudioCaptureService.ChunkDurationMs);
    this.statusSignal.set('capturing');
  }

  stop(): void {
    this.releaseCapture();

    if (this.statusSignal() !== 'error') {
      this.statusSignal.set('stopped');
    }
  }

  reset(): void {
    this.stop();
    this.transcriptSegments.set([]);
    this.pendingChunkCount.set(0);
    this.statusSignal.set('idle');
    this.errorMessageSignal.set(null);
  }

  overwriteTranscript(text: string): void {
    this.transcriptSegments.set(text ? [text] : []);
  }

  /** A failed chunk is not sent again, its text would arrive too late. */
  private async transcribeChunk(chunk: Blob): Promise<void> {
    if (chunk.size === 0) {
      return;
    }

    // Keeps the order when several chunks are on their way.
    const segmentIndex = this.transcriptSegments().length;
    this.transcriptSegments.update((segments) => [...segments, '']);
    this.pendingChunkCount.update((count) => count + 1);

    const formData = new FormData();
    formData.append('audio', chunk, `standup-chunk-${segmentIndex}.webm`);

    try {
      const response = await firstValueFrom(
        this.httpClient.post<AudioChunkTranscriptResponse>('/api/standup-scribe/transcribe', formData)
      );

      this.transcriptSegments.update((segments) =>
        segments.map((segment, index) => (index === segmentIndex ? response.text : segment))
      );
    } catch {
      this.errorMessageSignal.set(
        'Part of the audio could not be transcribed. Recording is continuing; check the transcript for gaps.'
      );
    } finally {
      this.pendingChunkCount.update((count) => Math.max(0, count - 1));
    }
  }

  /**
   * MediaRecorder only records the first audio track, so the two are mixed. Returns the system audio when there
   * is no microphone.
   */
  private async mixInMicrophone(systemAudioStream: MediaStream): Promise<MediaStream> {
    let microphoneStream: MediaStream;

    try {
      microphoneStream = await navigator.mediaDevices.getUserMedia({
        audio: {
          // Otherwise the microphone records the speakers again.
          echoCancellation: true,
          noiseSuppression: true,
          autoGainControl: true
        }
      });
    } catch {
      this.microphoneIncluded.set(false);
      return systemAudioStream;
    }

    try {
      const mixingContext = new AudioContext();
      const destination = mixingContext.createMediaStreamDestination();

      mixingContext.createMediaStreamSource(systemAudioStream).connect(destination);
      mixingContext.createMediaStreamSource(microphoneStream).connect(destination);

      this.mixingContext = mixingContext;
      this.microphoneStream = microphoneStream;
      this.microphoneIncluded.set(true);

      return destination.stream;
    } catch {
      this.stopStreamTracks(microphoneStream);
      this.microphoneIncluded.set(false);

      return systemAudioStream;
    }
  }

  /** Safari only supports MP4. */
  private resolveSupportedMimeType(): string {
    const candidates = ['audio/webm;codecs=opus', 'audio/webm', 'audio/mp4'];

    return candidates.find((candidate) => MediaRecorder.isTypeSupported(candidate)) ?? '';
  }

  private failWith(message: string): void {
    this.releaseCapture();
    this.statusSignal.set('error');
    this.errorMessageSignal.set(message);
  }

  /** Stopping a recorder sends one more chunk, so the handlers go first. */
  private releaseCapture(): void {
    const recorder = this.mediaRecorder;

    if (recorder) {
      recorder.ondataavailable = null;
      recorder.onerror = null;

      if (recorder.state !== 'inactive') {
        recorder.stop();
      }

      this.mediaRecorder = null;
    }

    if (this.capturedStream) {
      this.stopStreamTracks(this.capturedStream);
      this.capturedStream = null;
    }

    if (this.microphoneStream) {
      this.stopStreamTracks(this.microphoneStream);
      this.microphoneStream = null;
    }

    // Browsers limit the number of open audio contexts.
    if (this.mixingContext) {
      void this.mixingContext.close().catch(() => {
        // Already closed.
      });

      this.mixingContext = null;
    }

    this.microphoneIncluded.set(false);
  }

  private stopStreamTracks(stream: MediaStream): void {
    for (const track of stream.getTracks()) {
      track.stop();
    }
  }
}
