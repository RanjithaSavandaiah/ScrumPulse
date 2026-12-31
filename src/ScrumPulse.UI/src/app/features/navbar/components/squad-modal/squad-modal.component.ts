import { Component, inject, input, linkedSignal, output, signal } from '@angular/core';
import { FormField, form, maxLength, validate } from '@angular/forms/signals';
import { Observable } from 'rxjs';
import { IconComponent } from '../../../../core/components/icon/icon.component';
import { firstError, mandatory, text } from '../../../../core/forms/rules';
import { Team } from '../../../../core/models/scrum.models';
import { NotificationService } from '../../../../core/services/notification.service';
import { ScrumStateService } from '../../../../core/services/scrum-state.service';

export type SquadModalTab = 'create' | 'join';

const COPY_NOTIFICATION_DURATION_MS = 2000;

@Component({
  selector: 'app-squad-modal',
  imports: [FormField, IconComponent],
  templateUrl: './squad-modal.component.html',
  styleUrl: './squad-modal.component.css'
})
export class SquadModalComponent {
  protected readonly state = inject(ScrumStateService);
  private readonly notification = inject(NotificationService);

  readonly initialTab = input<SquadModalTab>('create');
  readonly reason = input<string | null>(null);
  readonly closed = output<void>();

  readonly tab = linkedSignal(() => this.initialTab());
  readonly error = linkedSignal(() => this.reason());
  readonly isBusy = signal(false);
  readonly isCopied = signal(false);

  readonly squad = signal({ name: '', description: '' });
  readonly squadFields = form(this.squad, path => {
    text(path.name, 'Squad name', { min: 2, max: 100, mandatory: true });
    text(path.description, 'Squad description', { max: 300 });
  });

  readonly invitation = signal({ joinCode: '', displayName: '' });
  readonly invitationFields = form(this.invitation, path => {
    mandatory(path.joinCode, 'Join code is mandatory');
    maxLength(path.joinCode, 20, { message: 'Join code cannot exceed 20 characters' });
    maxLength(path.displayName, 60, { message: 'Enter your name, between 2 and 60 characters' });
    validate(path.displayName, ({ value }) =>
      value().trim().length < 2 ? { kind: 'minLength', message: 'Enter your name, between 2 and 60 characters' } : undefined
    );
  });

  create(): void {
    if (this.isBusy()) return;

    this.error.set(this.state.canEditOrDelete() ? firstError(this.squadFields) : 'Only authenticated Scrum Masters can create new squads.');
    if (this.error()) return;

    const { name, description } = this.squad();
    this.send(this.state.createTeam({ name: name.trim(), description: description.trim() }), team =>
      this.notification.showSuccess('Squad Created', `Squad "${team.name}" was added.`, 'users')
    );
  }

  join(): void {
    if (this.isBusy()) return;

    this.error.set(firstError(this.invitationFields));
    if (this.error()) return;

    const { joinCode, displayName } = this.invitation();
    this.send(this.state.joinTeam({ joinCode: joinCode.trim().toUpperCase(), displayName: displayName.trim() }), team =>
      this.notification.showSuccess('Squad Joined', `You joined "${team.name}".`, 'users')
    );
  }

  private send(request: Observable<Team>, succeeded: (team: Team) => void): void {
    this.isBusy.set(true);
    request.subscribe({
      next: team => {
        this.isBusy.set(false);
        this.closed.emit();
        succeeded(team);
      },
      error: (failure: Error) => {
        this.isBusy.set(false);
        console.error('[SquadModalComponent] The squad was not opened:', failure);
        this.error.set(failure.message);
      }
    });
  }

  copyJoinCode(code: string): void {
    navigator.clipboard.writeText(code).then(
      () => {
        this.isCopied.set(true);
        setTimeout(() => this.isCopied.set(false), COPY_NOTIFICATION_DURATION_MS);
      },
      error => {
        console.warn('[SquadModalComponent] Failed to copy the join code:', error);
        this.error.set('The code could not be copied. Select it and copy it by hand.');
      }
    );
  }
}
