import { Component, OnInit, input, output, signal } from '@angular/core';
import { FormField, email, form } from '@angular/forms/signals';
import { IconComponent, IconName } from '../../../../core/components/icon/icon.component';
import { firstError, text } from '../../../../core/forms/rules';
import { RoleType, TeamMember } from '../../../../core/models/scrum.models';
import { injectSaving } from '../../../../core/services/dialog-saves.service';

export type NewMember = Pick<TeamMember, 'name' | 'role' | 'email' | 'location'>;

@Component({
  selector: 'app-add-member-modal',
  imports: [FormField, IconComponent],
  templateUrl: './add-member-modal.component.html',
  styleUrl: './add-member-modal.component.css'
})
export class AddMemberModalComponent implements OnInit {
  /** Somebody who is on the roster already. */
  readonly person = input<TeamMember | null>(null);
  /** Suggestions, so that a location is always written the same way. */
  readonly locations = input<string[]>([]);
  readonly close = output<void>();
  readonly save = output<NewMember>();

  readonly isSubmitting = injectSaving();
  readonly validationError = signal<string | null>(null);

  readonly member = signal<NewMember>({ name: '', role: 'Developer', email: '', location: 'Offshore' });
  readonly fields = form(this.member, path => {
    text(path.name, 'Squad member name', { min: 2, max: 100, mandatory: true });
    text(path.location, 'Location', { max: 50, mandatory: true });
    text(path.email, 'Work email', { max: 200 });
    email(path.email, { message: 'Enter a full email address, or leave it empty' });
  });

  readonly roles: { value: RoleType; label: string; icon: IconName; description: string }[] = [
    { value: 'Developer', label: 'Developer', icon: 'wrench', description: 'Builds the product' },
    { value: 'QaEngineer', label: 'QA Engineer', icon: 'shield-check', description: 'Tests the product' },
    { value: 'ScrumMaster', label: 'Scrum Master', icon: 'zap', description: 'Runs the sprint' },
    { value: 'Cdl', label: 'CDL', icon: 'award', description: 'Client Delivery Lead' },
    { value: 'ProductOwner', label: 'Product Owner', icon: 'building', description: 'Decides what is built' },
    { value: 'AgileCoach', label: 'Agile Coach', icon: 'target', description: 'Coaches the team' }
  ];

  ngOnInit(): void {
    const person = this.person();
    if (person) this.member.set({ name: person.name, role: person.role, email: person.email, location: person.location });
  }

  onSubmit(): void {
    if (this.isSubmitting()) return;

    const error = firstError(this.fields);
    this.validationError.set(error);
    if (error) return;

    const { name, role, email, location } = this.member();
    this.save.emit({ name: name.trim(), role, email: email.trim(), location: location.trim() });
  }
}
