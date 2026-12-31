import { Component, OnInit, inject, signal, input, output } from '@angular/core';

import { FormField, form, required, validate } from '@angular/forms/signals';
import { IconComponent, IconName } from '../../../../core/components/icon/icon.component';
import { firstError, text } from '../../../../core/forms/rules';
import { KudosRequest } from '../../../../core/models/requests';
import { BadgeType, TeamMember } from '../../../../core/models/scrum.models';
import { injectSaving } from '../../../../core/services/dialog-saves.service';
import { ScrumStateService } from '../../../../core/services/scrum-state.service';

import { CORE_PIPES } from '../../../../core/pipes';

@Component({
  selector: 'app-give-kudos-modal',
  imports: [FormField, IconComponent, ...CORE_PIPES],
  templateUrl: './give-kudos-modal.component.html',
  styleUrl: './give-kudos-modal.component.css'
})
export class GiveKudosModalComponent implements OnInit {
  state = inject(ScrumStateService);

  readonly members = input<TeamMember[]>([]);
  readonly close = output<void>();
  readonly save = output<KudosRequest>();

  readonly isSubmitting = injectSaving();
  readonly validationError = signal<string | null>(null);

  readonly kudos = signal<KudosRequest>({
    senderId: '',
    receiverId: '',
    badge: 'ProblemSolver',
    message: ''
  });

  readonly fields = form(this.kudos, path => {
    required(path.senderId, { message: 'Please select who is giving kudos' });
    required(path.receiverId, { message: 'Please select teammate to appreciate' });
    validate(path.receiverId, ({ value, valueOf }) =>
      value() && value() === valueOf(path.senderId)
        ? { kind: 'sameTeammate', message: 'Sender and recipient cannot be the same teammate' }
        : undefined
    );
    text(path.message, 'Appreciation message', { min: 2, max: 1000, mandatory: true });
  });

  get teamMembers(): TeamMember[] {
    return this.members().length > 0 ? this.members() : this.state.squadMembers();
  }

  ngOnInit(): void {
    if (!this.kudos().senderId && this.teamMembers.length > 0) {
      this.fields.senderId().value.set(this.teamMembers[0].id);
    }
    if (!this.kudos().receiverId && this.teamMembers.length > 1) {
      this.fields.receiverId().value.set(this.teamMembers[1].id);
    } else if (!this.kudos().receiverId && this.teamMembers.length > 0) {
      this.fields.receiverId().value.set(this.teamMembers[0].id);
    }
  }

  badges: { value: BadgeType; label: string; icon: IconName; description: string }[] = [
    { value: 'ProblemSolver', label: 'Problem Solver', icon: 'rocket', description: 'Solved a hard problem' },
    { value: 'TeamPlayer', label: 'Team Player', icon: 'users', description: 'Helped a colleague' },
    { value: 'GoalCrusher', label: 'Goal Crusher', icon: 'target', description: 'Finished what was promised' },
    { value: 'QualityGuardian', label: 'Quality Guardian', icon: 'shield-check', description: 'Careful testing' },
    { value: 'InnovationStar', label: 'Innovation Star', icon: 'zap', description: 'Had a good idea' },
    { value: 'ClientShoutout', label: 'Client Shoutout', icon: 'star', description: 'Praised by the client' }
  ];

  presets = [
    'Thanks for the quick review and for pairing with me.',
    'Your tech talk was easy to follow.',
    'QA found nothing in your last story.',
    'The client liked your demo.'
  ];

  setPreset(preset: string): void {
    this.fields.message().value.set(preset);
  }

  onSubmit(): void {
    if (this.isSubmitting()) return;

    const error = firstError(this.fields);
    this.validationError.set(error);
    if (error) return;

    this.save.emit({ ...this.kudos(), message: this.kudos().message.trim() });
  }
}
