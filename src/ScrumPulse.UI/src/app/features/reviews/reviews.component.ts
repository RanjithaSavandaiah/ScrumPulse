import { Component, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { ScrumStateService } from '../../core/services/scrum-state.service';
import { DialogSaves } from '../../core/services/dialog-saves.service';
import { ReviewActions } from '../../core/state';
import { IconComponent } from '../../core/components/icon/icon.component';
import { RecordFeedbackModalComponent } from './components/record-feedback-modal/record-feedback-modal.component';
import { ConfirmModalComponent } from '../../core/components/confirm-modal/confirm-modal.component';
import { CleanNamePipe } from '../../core/pipes/clean-name.pipe';
import { ReviewRequest } from '../../core/models/requests';
import { MonthlyFeedback } from '../../core/models/scrum.models';

@Component({
  selector: 'app-reviews',
  imports: [IconComponent, RecordFeedbackModalComponent, ConfirmModalComponent, CleanNamePipe, DatePipe],
  templateUrl: './reviews.component.html',
  styleUrl: './reviews.component.css'
})
export class ReviewsComponent {
  state = inject(ScrumStateService);
  private readonly saves = inject(DialogSaves);
  readonly showFeedbackModal = signal(false);
  readonly selectedFeedbackForEdit = signal<MonthlyFeedback | null>(null);
  readonly feedbackToDelete = signal<MonthlyFeedback | null>(null);

  readonly squadFeedbacks = computed(() => {
    const list = this.state.monthlyFeedbacks();
    const current = this.state.currentTeam();
    if (!current) return list;
    const squadMemberIds = new Set(this.state.squadMembers().map(member => member.id.toLowerCase().trim()));
    return list.filter(feedback => feedback.teamMemberId && squadMemberIds.has(feedback.teamMemberId.toLowerCase().trim()));
  });

  onOpenCreateModal(): void {
    this.selectedFeedbackForEdit.set(null);
    this.showFeedbackModal.set(true);
  }

  onOpenEditModal(feedback: MonthlyFeedback): void {
    this.selectedFeedbackForEdit.set(feedback);
    this.showFeedbackModal.set(true);
  }

  onCloseFeedbackModal(): void {
    this.selectedFeedbackForEdit.set(null);
    this.showFeedbackModal.set(false);
  }

  onSaveFeedback(feedbackData: ReviewRequest): void {
    const editItem = this.selectedFeedbackForEdit();
    if (editItem) {
      this.saves.closeWhenSaved(ReviewActions.updateFeedbackSuccess, () => this.state.updateMonthlyFeedback(editItem.id, feedbackData), () => this.onCloseFeedbackModal());
    } else {
      this.saves.closeWhenSaved(ReviewActions.submitFeedbackSuccess, () => this.state.submitFeedback(feedbackData), () => this.onCloseFeedbackModal());
    }
  }

  onPromptDeleteFeedback(feedback: MonthlyFeedback): void {
    this.feedbackToDelete.set(feedback);
  }

  onConfirmDeleteFeedback(): void {
    const target = this.feedbackToDelete();
    if (target?.id) {
      this.state.deleteMonthlyFeedback(target.id);
      this.feedbackToDelete.set(null);
    }
  }

  onDeleteFromModal(id: string): void {
    this.state.deleteMonthlyFeedback(id);
    this.onCloseFeedbackModal();
  }
}
