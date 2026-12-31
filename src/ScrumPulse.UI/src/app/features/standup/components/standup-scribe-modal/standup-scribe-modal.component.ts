import { HttpClient } from '@angular/common/http';
import { Component, DestroyRef, inject, input, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MeetingAudioCaptureService } from '../../../../core/services/meeting-audio-capture.service';

interface AutoLoggedStandupsResponse {
  savedCount: number;
  savedMemberNames: string[];
  skippedSpeakers: string[];
  wasModelGenerated: boolean;
}

type ScribeStage = 'consent' | 'capture' | 'result';

/**
 * Records a standup and saves the updates. Asks first whether everybody knows about the recording, and lists
 * people whose update could not be matched.
 */
@Component({
  selector: 'app-standup-scribe-modal',
  templateUrl: './standup-scribe-modal.component.html',
  styleUrl: './standup-scribe-modal.component.css'
})
export class StandupScribeModalComponent {
  readonly sprintId = input<string | null>(null);

  readonly standupsLogged = output<number>();

  readonly closed = output<void>();

  protected readonly capture = inject(MeetingAudioCaptureService);

  private readonly httpClient = inject(HttpClient);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly stage = signal<ScribeStage>('consent');
  protected readonly hasConfirmedSquadWasTold = signal(false);
  protected readonly isLogging = signal(false);
  protected readonly loggingError = signal<string | null>(null);

  protected readonly savedCount = signal(0);
  protected readonly savedMemberNames = signal<string[]>([]);
  protected readonly skippedSpeakers = signal<string[]>([]);
  protected readonly wasModelGenerated = signal(true);

  /** Same minimum as the server. */
  private static readonly MinimumTranscriptLength = 40;

  protected get canStartCapture(): boolean {
    return this.hasConfirmedSquadWasTold() && this.capture.isSupported;
  }

  protected get canLogStandups(): boolean {
    return (
      this.capture.transcript().trim().length >= StandupScribeModalComponent.MinimumTranscriptLength &&
      !this.isLogging()
    );
  }

  protected async beginCapture(): Promise<void> {
    if (!this.canStartCapture) {
      return;
    }

    this.stage.set('capture');
    await this.capture.start();
  }

  protected beginManualEntry(): void {
    this.stage.set('capture');
  }

  protected async toggleCapture(): Promise<void> {
    if (this.capture.isCapturing()) {
      this.capture.stop();
      return;
    }

    await this.capture.start();
  }

  protected onTranscriptEdited(text: string): void {
    this.capture.overwriteTranscript(text);
  }

  protected logStandups(): void {
    if (!this.canLogStandups) {
      return;
    }

    // Stop first, otherwise the transcript keeps growing.
    this.capture.stop();

    this.isLogging.set(true);
    this.loggingError.set(null);

    this.httpClient
      .post<AutoLoggedStandupsResponse>('/api/standup-scribe/auto-log', {
        transcript: this.capture.transcript().trim(),
        sprintId: this.sprintId()
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (response) => {
          this.savedCount.set(response.savedCount);
          this.savedMemberNames.set(response.savedMemberNames);
          this.skippedSpeakers.set(response.skippedSpeakers);
          this.wasModelGenerated.set(response.wasModelGenerated);
          this.isLogging.set(false);
          this.stage.set('result');
          this.standupsLogged.emit(response.savedCount);
        },
        error: () => {
          this.isLogging.set(false);
          this.loggingError.set(
            'The standups could not be logged. The transcript is still here, so you can try again or log the updates manually.'
          );
        }
      });
  }

  protected close(): void {
    this.capture.reset();
    this.closed.emit();
  }
}
