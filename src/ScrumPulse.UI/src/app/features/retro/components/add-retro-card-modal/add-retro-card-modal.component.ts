import { Component, OnInit, signal, input, output } from '@angular/core';

import { FormField, disabled, form } from '@angular/forms/signals';
import { IconComponent, IconName } from '../../../../core/components/icon/icon.component';
import { firstError, mandatory, text } from '../../../../core/forms/rules';
import { RetroCard, RetroCategory, TeamMember } from '../../../../core/models/scrum.models';
import { injectSaving } from '../../../../core/services/dialog-saves.service';
import { RoleLabelPipe } from '../../../../core/pipes';
import { VoiceInputDirective } from '../../../../core/directives/voice-input.directive';

export interface RetroCardForm {
  category: RetroCategory;
  authorId: string;
  content: string;
  isAnonymous: boolean;
}

@Component({
  selector: 'app-add-retro-card-modal',
  imports: [FormField, IconComponent, VoiceInputDirective, RoleLabelPipe],
  templateUrl: './add-retro-card-modal.component.html',
  styleUrl: './add-retro-card-modal.component.css'
})
export class AddRetroCardModalComponent implements OnInit {
  readonly members = input<TeamMember[]>([]);
  readonly editingCard = input<(RetroCard | null) | undefined>(null);
  readonly close = output<void>();
  readonly save = output<RetroCardForm>();

  readonly isSubmitting = injectSaving();
  readonly validationError = signal<string | null>(null);

  readonly card = signal<RetroCardForm>({
    category: 'WentWell',
    authorId: '',
    content: '',
    isAnonymous: false
  });

  readonly fields = form(this.card, path => {
    text(path.content, 'Retrospective note', { max: 1000 });
    mandatory(path.content, 'Retrospective note content is mandatory');
    disabled(path.authorId, ({ valueOf }) => valueOf(path.isAnonymous));
  });

  ngOnInit(): void {
    const editingCard = this.editingCard();
    if (editingCard) {
      this.card.set({
        category: editingCard.category || 'WentWell',
        authorId: editingCard.authorId || '',
        content: editingCard.content || '',
        isAnonymous: !!editingCard.isAnonymous
      });
    }
  }

  categories: { value: RetroCategory; label: string; icon: IconName; color: string; description: string }[] = [
    { value: 'WentWell', label: 'Went Well', icon: 'smile', color: 'var(--success-text)', description: 'Keep doing this' },
    { value: 'DidntGoWell', label: "Didn't Go Well", icon: 'frown', color: 'var(--danger-text)', description: 'What got in the way' },
    { value: 'Ideas', label: 'Ideas & Experiments', icon: 'lightbulb', color: 'var(--secondary-text)', description: 'Something to try' }
  ];

  presets = [
    'Pairing in the morning made reviews faster.',
    'No story changed during the sprint.',
    'Staging was down for half a day.',
    'Automate the regression tests.'
  ];

  applyPreset(preset: string): void {
    this.fields.content().value.set(preset);
  }

  onSubmit(): void {
    if (this.isSubmitting()) return;

    const error = firstError(this.fields);
    this.validationError.set(error);
    if (error) return;

    this.save.emit({ ...this.card(), content: this.card().content.trim() });
  }
}
