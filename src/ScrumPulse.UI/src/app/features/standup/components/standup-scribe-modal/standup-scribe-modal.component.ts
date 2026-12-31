import { HttpClient } from '@angular/common/http';
import { DecimalPipe } from '@angular/common';
import { Component, DestroyRef, computed, inject, input, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormField, applyEach, form, validate } from '@angular/forms/signals';
import { DemoModeService } from '../../../../demo/demo-mode.service';
import { DEMO_TRANSCRIPT } from '../../../../demo/demo-transcript';
import { firstError, text } from '../../../../core/forms/rules';
import { CORE_PIPES } from '../../../../core/pipes';
import { MeetingAudioCaptureService } from '../../../../core/services/meeting-audio-capture.service';
import { ScrumStateService } from '../../../../core/services/scrum-state.service';

interface StandupDraftResponse {
  drafts: {
    teamMemberId: string | null;
    yesterdaySummary: string;
    todayPlan: string;
    blockersText: string | null;
    confidence: number;
  }[];
  unmatchedSpeakers: string[];
  wasModelGenerated: boolean;
}

interface SuggestedUpdate {
  /** Empty means that it is not saved. */
  teamMemberId: string;
  yesterdaySummary: string;
  todayPlan: string;
  blockersText: string;
  isUncertain: boolean;
}

type ScribeStage = 'consent' | 'capture' | 'review' | 'result';

/** Below this the model was mostly guessing who spoke. */
const CERTAIN_ENOUGH = 0.5;

/**
 * Records a standup and suggests an update per person. Asks first whether everybody knows about the recording, and
 * saves nothing before the Scrum Master has checked it.
 */
@Component({
  selector: 'app-standup-scribe-modal',
  imports: [DecimalPipe, FormField, ...CORE_PIPES],
  templateUrl: './standup-scribe-modal.component.html',
  styleUrl: './standup-scribe-modal.component.css'
})
export class StandupScribeModalComponent {
  readonly sprintId = input<string | null>(null);

  readonly standupsLogged = output<number>();

  readonly closed = output<void>();

  protected readonly capture = inject(MeetingAudioCaptureService);

  protected readonly state = inject(ScrumStateService);

  /** The demo neither records nor sends anything. */
  protected readonly isDemo = inject(DemoModeService).isActive;

  private readonly httpClient = inject(HttpClient);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly stage = signal<ScribeStage>('consent');
  protected readonly hasConfirmedSquadWasTold = signal(false);
  protected readonly isWorking = signal(false);
  protected readonly errorMessage = signal<string | null>(null);

  protected readonly review = signal<{ updates: SuggestedUpdate[] }>({ updates: [] });

  protected readonly fields = form(this.review, path => {
    applyEach(path.updates, update => {
      text(update.yesterdaySummary, 'Yesterday', { max: 1000 });
      text(update.todayPlan, 'Today', { max: 1000 });
      text(update.blockersText, 'Blockers', { max: 1000 });
      validate(update, ({ value }) => {
        const { teamMemberId, yesterdaySummary, todayPlan, blockersText } = value();
        return teamMemberId && !`${yesterdaySummary}${todayPlan}${blockersText}`.trim()
          ? { kind: 'empty', message: 'An update has no text. Add some, or choose not to save it.' }
          : undefined;
      });
    });

    validate(path.updates, ({ value }) => {
      const people = value().map(update => update.teamMemberId).filter(Boolean);
      return new Set(people).size < people.length
        ? { kind: 'duplicate', message: 'Two updates are for the same person. Put them together, and do not save the other one.' }
        : undefined;
    });
  });

  protected readonly updatesToSave = computed(() => this.review().updates.filter(update => update.teamMemberId));

  protected readonly savedCount = signal(0);
  protected readonly skippedSpeakers = signal<string[]>([]);
  protected readonly wasModelGenerated = signal(true);

  /** The same limits as on the server. */
  private static readonly MinimumTranscriptLength = 40;
  protected readonly maximumTranscriptLength = 14_000;

  protected readonly transcriptLength = computed(() => this.capture.transcript().trim().length);

  protected get canStartCapture(): boolean {
    return this.hasConfirmedSquadWasTold() && this.capture.isSupported;
  }

  protected get canSuggest(): boolean {
    return (
      this.transcriptLength() >= StandupScribeModalComponent.MinimumTranscriptLength &&
      this.transcriptLength() <= this.maximumTranscriptLength &&
      !this.isWorking()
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

  protected usePreparedTranscript(): void {
    this.capture.overwriteTranscript(DEMO_TRANSCRIPT);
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

  protected suggestUpdates(): void {
    if (!this.canSuggest) {
      return;
    }

    // Stop first, otherwise the transcript keeps growing.
    this.capture.stop();

    this.isWorking.set(true);
    this.errorMessage.set(null);

    this.httpClient
      .post<StandupDraftResponse>('/api/standup-scribe/draft', { transcript: this.capture.transcript().trim(), sprintId: this.sprintId() })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: response => {
          this.review.set({
            updates: response.drafts.map(draft => ({
              teamMemberId: draft.teamMemberId ?? '',
              yesterdaySummary: draft.yesterdaySummary,
              todayPlan: draft.todayPlan,
              blockersText: draft.blockersText ?? '',
              isUncertain: draft.confidence < CERTAIN_ENOUGH
            }))
          });
          this.skippedSpeakers.set(response.unmatchedSpeakers);
          this.wasModelGenerated.set(response.wasModelGenerated);
          this.isWorking.set(false);
          this.stage.set(response.wasModelGenerated && response.drafts.length > 0 ? 'review' : 'result');
        },
        error: () => {
          this.isWorking.set(false);
          this.errorMessage.set('The transcript could not be split. It is still here, so you can try again or log the updates yourself.');
        }
      });
  }

  protected save(): void {
    if (this.isWorking()) return;

    const error = firstError(this.fields);
    this.errorMessage.set(error);
    if (error) return;

    const standups = this.updatesToSave().map(({ teamMemberId, yesterdaySummary, todayPlan, blockersText }) => ({
      teamMemberId,
      yesterdaySummary,
      todayPlan,
      blockersText
    }));

    this.isWorking.set(true);
    this.httpClient
      .post<{ savedCount: number }>('/api/standup-scribe/save', { standups, sprintId: this.sprintId() })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: ({ savedCount }) => {
          this.savedCount.set(savedCount);
          this.isWorking.set(false);
          this.stage.set('result');
          this.standupsLogged.emit(savedCount);
        },
        error: () => {
          this.isWorking.set(false);
          this.errorMessage.set('The updates could not be saved. They are still here, so you can try again.');
        }
      });
  }

  protected backToTranscript(): void {
    this.errorMessage.set(null);
    this.stage.set('capture');
  }

  /** A click next to the dialog must not throw away a transcript or a review. */
  protected onBackdropClick(): void {
    if (this.stage() === 'consent' || this.stage() === 'result') this.close();
  }

  protected close(): void {
    this.capture.reset();
    this.closed.emit();
  }
}
