import { Component, OnInit, input, output, signal } from '@angular/core';
import { FormField, form } from '@angular/forms/signals';
import { IconComponent } from '../../../../core/components/icon/icon.component';
import { firstError, text } from '../../../../core/forms/rules';
import { RetroActionItem, TeamMember } from '../../../../core/models/scrum.models';
import { injectSaving } from '../../../../core/services/dialog-saves.service';
import { ONE_WEEK_IN_MS } from '../../../../core/utils/date-utils';

export interface RetroActionForm {
  title: string;
  assigneeId: string;
  dueDate: string;
  isCompleted: boolean;
}

@Component({
  selector: 'app-retro-action-modal',
  imports: [FormField, IconComponent],
  templateUrl: './retro-action-modal.component.html',
  styleUrl: './retro-action-modal.component.css'
})
export class RetroActionModalComponent implements OnInit {
  readonly action = input<RetroActionItem | null>(null);
  readonly members = input<TeamMember[]>([]);
  readonly close = output<void>();
  readonly save = output<RetroActionForm>();

  readonly isSubmitting = injectSaving();
  readonly validationError = signal<string | null>(null);

  readonly draft = signal<RetroActionForm>({
    title: '',
    assigneeId: '',
    dueDate: new Date(Date.now() + ONE_WEEK_IN_MS).toISOString().split('T')[0],
    isCompleted: false
  });

  readonly fields = form(this.draft, path => text(path.title, 'Action item title', { min: 2, max: 300, mandatory: true }));

  ngOnInit(): void {
    const action = this.action();
    if (action) {
      this.draft.set({
        title: action.title,
        assigneeId: action.assigneeId || '',
        dueDate: action.dueDate ? new Date(action.dueDate).toISOString().split('T')[0] : '',
        isCompleted: !!action.isCompleted
      });
    } else {
      this.fields.assigneeId().value.set(this.members()[0]?.id ?? '');
    }
  }

  onSubmit(): void {
    if (this.isSubmitting()) return;

    const error = firstError(this.fields);
    this.validationError.set(error);
    if (error) return;

    this.save.emit({ ...this.draft(), title: this.draft().title.trim() });
  }
}
