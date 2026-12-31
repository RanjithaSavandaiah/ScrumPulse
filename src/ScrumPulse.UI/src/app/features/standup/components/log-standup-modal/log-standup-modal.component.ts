import { Component, OnInit, inject, signal, input, output } from '@angular/core';

import { FormField, form, required } from '@angular/forms/signals';
import { IconComponent, IconName } from '../../../../core/components/icon/icon.component';
import { firstError, numberBetween, text } from '../../../../core/forms/rules';
import { StandupRequest } from '../../../../core/models/requests';
import { DailyStandup, TeamMember } from '../../../../core/models/scrum.models';
import { injectSaving } from '../../../../core/services/dialog-saves.service';
import { ScrumStateService } from '../../../../core/services/scrum-state.service';
import { isDeliveryRole } from '../../../../core/utils/format-utils';

import { CORE_PIPES } from '../../../../core/pipes';
import { VoiceInputDirective } from '../../../../core/directives/voice-input.directive';

export const DEFAULT_STANDUP_MOOD_SCORE = 5;

@Component({
  selector: 'app-log-standup-modal',
  imports: [FormField, IconComponent, ...CORE_PIPES, VoiceInputDirective],
  templateUrl: './log-standup-modal.component.html',
  styleUrl: './log-standup-modal.component.css'
})
export class LogStandupModalComponent implements OnInit {
  state = inject(ScrumStateService);

  readonly members = input<TeamMember[]>([]);
  readonly editStandup = input<DailyStandup | null>(null);
  readonly close = output<void>();
  readonly save = output<StandupRequest>();
  readonly delete = output<string>();

  readonly isSubmitting = injectSaving();
  readonly validationError = signal<string | null>(null);

  readonly standup = signal<StandupRequest>({
    teamMemberId: '',
    yesterdaySummary: '',
    todayPlan: '',
    blockersText: 'None',
    moodScore: DEFAULT_STANDUP_MOOD_SCORE
  });

  readonly fields = form(this.standup, path => {
    required(path.teamMemberId, { message: 'Please select a team member' });
    text(path.yesterdaySummary, "Yesterday's accomplishments", { max: 1000, mandatory: true });
    text(path.todayPlan, "Today's commitment", { max: 1000, mandatory: true });
    text(path.blockersText, 'Blockers text', { max: 1000 });
    numberBetween(path.moodScore, 1, 5, 'Mood score must be between 1 and 5');
  });

  get isEditMode(): boolean {
    return !!this.editStandup();
  }

  get teamMembers(): TeamMember[] {
    const list = this.members().length > 0 ? this.members() : this.state.squadMembers();
    return list.filter(member => isDeliveryRole(member.role));
  }

  ngOnInit(): void {
    const editStandup = this.editStandup();
    if (editStandup) {
      this.standup.set({
        teamMemberId: editStandup.teamMemberId || '',
        yesterdaySummary: editStandup.yesterdaySummary || '',
        todayPlan: editStandup.todayPlan || '',
        blockersText: editStandup.blockersText || 'None',
        moodScore: editStandup.moodScore || DEFAULT_STANDUP_MOOD_SCORE
      });
    } else if (!this.standup().teamMemberId && this.teamMembers.length > 0) {
      this.fields.teamMemberId().value.set(this.teamMembers[0].id);
    }
  }

  yesterdayPresets = [
    'Merged my feature branch',
    'Reviewed a pull request',
    'Fixed a bug',
    'Cleaned up an API endpoint'
  ];

  todayPresets = [
    'Work on the login',
    'Test on staging',
    'Pair on the design',
    'Refine stories'
  ];

  blockerPresets = [
    'None',
    'Waiting for database access',
    'Waiting for the client to approve the API',
    'Staging is down'
  ];

  energyLevels: { score: number; icon: IconName; label: string; description: string }[] = [
    { score: 5, icon: 'sparkles', label: 'Peak Flow', description: 'Great' },
    { score: 4, icon: 'zap', label: 'High Energy', description: 'Good' },
    { score: 3, icon: 'smile', label: 'Steady Cadence', description: 'Normal' },
    { score: 2, icon: 'clock', label: 'Fatigued', description: 'Tired' },
    { score: 1, icon: 'shield-alert', label: 'Stuck / Blocked', description: 'I need help' }
  ];

  appendYesterday(text: string): void {
    this.fields.yesterdaySummary().value.update(current => (current ? `${current}; ${text}` : text));
  }

  appendToday(text: string): void {
    this.fields.todayPlan().value.update(current => (current ? `${current}; ${text}` : text));
  }

  setBlocker(text: string): void {
    this.fields.blockersText().value.set(text);
  }

  onSubmit(): void {
    if (this.isSubmitting()) return;

    const error = firstError(this.fields);
    this.validationError.set(error);
    if (error) return;

    this.save.emit(this.standup());
  }

  onDelete(): void {
    const editStandup = this.editStandup();
    if (editStandup) {
      this.delete.emit(editStandup.id);
    }
  }
}
