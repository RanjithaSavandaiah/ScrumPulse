import { Component, OnInit, inject, signal, input, output } from '@angular/core';

import { FormField, form, required } from '@angular/forms/signals';
import { IconComponent, IconName } from '../../../../core/components/icon/icon.component';
import { firstError, numberBetween, text } from '../../../../core/forms/rules';
import { ReviewRequest } from '../../../../core/models/requests';
import { MonthlyFeedback, TeamMember } from '../../../../core/models/scrum.models';
import { injectSaving } from '../../../../core/services/dialog-saves.service';
import { ScrumStateService } from '../../../../core/services/scrum-state.service';
import { RoleLabelPipe } from '../../../../core/pipes';
import { VoiceInputDirective } from '../../../../core/directives/voice-input.directive';

@Component({
  selector: 'app-record-feedback-modal',
  imports: [FormField, IconComponent, VoiceInputDirective, RoleLabelPipe],
  templateUrl: './record-feedback-modal.component.html',
  styleUrl: './record-feedback-modal.component.css'
})
export class RecordFeedbackModalComponent implements OnInit {
  state = inject(ScrumStateService);

  readonly members = input<TeamMember[]>([]);
  readonly editFeedback = input<MonthlyFeedback | null>(null);
  readonly close = output<void>();
  readonly save = output<ReviewRequest>();
  readonly delete = output<string>();

  readonly isSubmitting = injectSaving();
  readonly validationError = signal<string | null>(null);

  readonly feedback = signal<ReviewRequest>({
    teamMemberId: '',
    monthYear: new Date().toISOString().slice(0, 7),
    scrumMasterFeedback: '',
    cdlFeedback: '',
    clientFeedback: '',
    selfReflection: '',
    smRating: 5,
    happinessIndex: 5,
    actionItems: '',
    nextMonthGoals: ''
  });

  readonly fields = form(this.feedback, path => {
    required(path.teamMemberId, { message: 'Please select a team member' });
    required(path.monthYear, { message: 'Month/Year is mandatory' });
    text(path.scrumMasterFeedback, 'Scrum Master feedback', { max: 4000, mandatory: true });
    text(path.cdlFeedback, 'CDL feedback', { max: 4000 });
    text(path.clientFeedback, 'Client feedback', { max: 4000 });
    text(path.selfReflection, 'Self reflection', { max: 4000 });
    text(path.actionItems, 'Agreed actions and goals', { max: 2000 });
    text(path.nextMonthGoals, 'Agreed actions and goals', { max: 2000 });
    numberBetween(path.smRating, 1, 5, 'Rating must be between 1 and 5');
  });

  get teamMembers(): TeamMember[] {
    return this.members().length > 0 ? this.members() : this.state.squadMembers();
  }

  ngOnInit(): void {
    const editFeedback = this.editFeedback();
    if (editFeedback) {
      this.feedback.set({
        teamMemberId: editFeedback.teamMemberId || '',
        monthYear: editFeedback.monthYear || new Date().toISOString().slice(0, 7),
        scrumMasterFeedback: editFeedback.scrumMasterFeedback || '',
        cdlFeedback: editFeedback.cdlFeedback || '',
        clientFeedback: editFeedback.clientFeedback || '',
        selfReflection: editFeedback.selfReflection || '',
        smRating: editFeedback.smRating || 5,
        happinessIndex: editFeedback.happinessIndex || 5,
        actionItems: editFeedback.actionItems || '',
        nextMonthGoals: editFeedback.nextMonthGoals || ''
      });
    } else if (!this.feedback().teamMemberId && this.teamMembers.length > 0) {
      this.fields.teamMemberId().value.set(this.teamMembers[0].id);
    }
  }

  onSubmit(): void {
    if (this.isSubmitting()) return;

    const error = firstError(this.fields);
    this.validationError.set(error);
    if (error) return;

    this.save.emit({ ...this.feedback(), scrumMasterFeedback: this.feedback().scrumMasterFeedback.trim() });
  }

  onDelete(): void {
    const editFeedback = this.editFeedback();
    if (editFeedback?.id) {
      this.delete.emit(editFeedback.id);
    }
  }

  happinessDials: { score: number; icon: IconName; label: string }[] = [
    { score: 5, icon: 'sparkles', label: 'Exceptional (5/5)' },
    { score: 4, icon: 'zap', label: 'Thriving (4/5)' },
    { score: 3, icon: 'smile', label: 'Satisfied (3/5)' },
    { score: 2, icon: 'clock', label: 'Neutral (2/5)' },
    { score: 1, icon: 'shield-alert', label: 'At Risk (1/5)' }
  ];

  smPresets = [
    'Reliable, and no bugs in production',
    'Quick with reviews, pairs often',
    'Clear standup updates'
  ];

  cdlPresets = [
    'Ready for a senior role',
    'Good tech talks',
    'Works well with other squads'
  ];

  clientPresets = [
    'Client trusts the demos',
    'Client likes the early updates',
    'Questions are answered quickly'
  ];

  selfPresets = [
    'I finished everything I planned',
    'I improved the tests',
    'I worked with the onshore team on the API'
  ];

  setSmFeedback(preset: string): void { this.fields.scrumMasterFeedback().value.set(preset); }
  setCdlFeedback(preset: string): void { this.fields.cdlFeedback().value.set(preset); }
  setClientFeedback(preset: string): void { this.fields.clientFeedback().value.set(preset); }
  setSelfReflection(preset: string): void { this.fields.selfReflection().value.set(preset); }
}
