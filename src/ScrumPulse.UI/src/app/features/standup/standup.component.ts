import { Component, computed, DestroyRef, effect, inject, signal, OnDestroy } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';

import { ScrumStateService } from '../../core/services/scrum-state.service';
import { DialogSaves } from '../../core/services/dialog-saves.service';
import { StandupActions } from '../../core/state';
import { NotificationService } from '../../core/services/notification.service';
import { MeetingAudioCaptureService } from '../../core/services/meeting-audio-capture.service';
import { StandupRequest } from '../../core/models/requests';
import { DailyStandup } from '../../core/models/scrum.models';
import { StandupFeedComponent } from './components/standup-feed/standup-feed.component';
import { StandupTimerComponent } from './components/standup-timer/standup-timer.component';
import { LogStandupModalComponent } from './components/log-standup-modal/log-standup-modal.component';
import { StandupScribeModalComponent } from './components/standup-scribe-modal/standup-scribe-modal.component';
import { isDeliveryRole } from '../../core/utils/format-utils';

export const DEFAULT_STANDUP_SPEAKER_SECONDS = 120;
export const TIMER_TICK_INTERVAL_MS = 1000;

@Component({
  selector: 'app-standup',
  imports: [
    StandupFeedComponent,
    StandupTimerComponent,
    LogStandupModalComponent,
    StandupScribeModalComponent
],
  templateUrl: './standup.component.html',
  styleUrl: './standup.component.css'
})
export class StandupComponent implements OnDestroy {
  state = inject(ScrumStateService);
  private readonly saves = inject(DialogSaves);
  notification = inject(NotificationService);
  private readonly audioCapture = inject(MeetingAudioCaptureService);
  private readonly destroyRef = inject(DestroyRef);

  readonly showStandupModal = signal(false);
  readonly selectedEditStandup = signal<DailyStandup | null>(null);

  readonly showScribeModal = signal(false);

  readonly scribeAvailable = signal(false);

  readonly timerSeconds = signal<number>(DEFAULT_STANDUP_SPEAKER_SECONDS);
  readonly timerRunning = signal<boolean>(false);
  readonly currentSpeakerIndex = signal<number>(0);
  private timerInterval: ReturnType<typeof setInterval> | null = null;

  readonly contributingMembers = computed(() => {
    return this.state.squadMembers().filter(member => isDeliveryRole(member.role));
  });

  constructor() {
    effect(() => {
      if (!this.state.isScrumMaster()) {
        return;
      }

      this.audioCapture.getScribeStatus().pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
        next: status => this.scribeAvailable.set(status.draftingAvailable === true),
        error: () => this.scribeAvailable.set(false)
      });
    });
  }

  openCreateStandup(): void {
    this.selectedEditStandup.set(null);
    this.showStandupModal.set(true);
  }

  openVoiceScribe(): void {
    this.showScribeModal.set(true);
  }

  /** The server has saved the updates, so load them. The dialog stays open to show who is missing. */
  onScribeLogged(savedCount: number): void {
    if (savedCount > 0) {
      this.state.refreshAllData();
      this.notification.showSuccess(
        'Standups logged',
        `${savedCount} update${savedCount === 1 ? '' : 's'} captured from the call.`
      );
    }
  }

  openEditStandup(standup: DailyStandup): void {
    this.selectedEditStandup.set(standup);
    this.showStandupModal.set(true);
  }

  toggleTimer(): void {
    if (this.timerRunning()) {
      this.pauseTimer();
    } else {
      this.startTimer();
    }
  }

  startTimer(): void {
    if (this.timerInterval) clearInterval(this.timerInterval);
    this.timerRunning.set(true);

    this.timerInterval = setInterval(() => {
      if (this.timerSeconds() > 0) {
        this.timerSeconds.update(previousSeconds => previousSeconds - 1);
      } else {
        this.nextSpeaker();
      }
    }, TIMER_TICK_INTERVAL_MS);
  }

  pauseTimer(): void {
    this.timerRunning.set(false);
    if (this.timerInterval) {
      clearInterval(this.timerInterval);
      this.timerInterval = null;
    }
  }

  resetTimer(): void {
    this.pauseTimer();
    this.timerSeconds.set(DEFAULT_STANDUP_SPEAKER_SECONDS);
  }

  nextSpeaker(): void {
    this.resetTimer();
    const list = this.contributingMembers();
    if (list.length > 0) {
      this.currentSpeakerIndex.update(currentIndex => (currentIndex + 1) % list.length);
    }
  }

  selectSpeaker(index: number): void {
    this.currentSpeakerIndex.set(index);
    this.resetTimer();
  }

  onSaveStandup(standupData: StandupRequest): void {
    const editItem = this.selectedEditStandup();
    if (editItem) {
      const changes = { ...standupData, sprintId: editItem.sprintId || this.state.activeSprint()?.id };
      this.saves.closeWhenSaved(StandupActions.updateStandupSuccess, () => this.state.updateStandup(editItem.id, changes), () => this.closeStandupModal());
    } else {
      const standup = { ...standupData, sprintId: this.state.activeSprint()?.id };
      this.saves.closeWhenSaved(StandupActions.submitStandupSuccess, () => this.state.submitStandup(standup), () => this.closeStandupModal());
    }
  }

  closeStandupModal(): void {
    this.showStandupModal.set(false);
    this.selectedEditStandup.set(null);
  }

  onDeleteStandup(id: string): void {
    this.state.deleteStandup(id);
    this.closeStandupModal();
  }

  ngOnDestroy(): void {
    if (this.timerInterval) {
      clearInterval(this.timerInterval);
      this.timerInterval = null;
    }
  }
}
