import { Component, output, signal } from '@angular/core';
import { FormField, form } from '@angular/forms/signals';
import { IconComponent, IconName } from '../../../../core/components/icon/icon.component';
import { firstError, text } from '../../../../core/forms/rules';
import { RoleType } from '../../../../core/models/scrum.models';
import { injectSaving } from '../../../../core/services/dialog-saves.service';

export interface NewMember {
  name: string;
  role: RoleType;
}

@Component({
  selector: 'app-add-member-modal',
  imports: [FormField, IconComponent],
  templateUrl: './add-member-modal.component.html',
  styleUrl: './add-member-modal.component.css'
})
export class AddMemberModalComponent {
  readonly close = output<void>();
  readonly save = output<NewMember>();

  readonly isSubmitting = injectSaving();
  readonly validationError = signal<string | null>(null);

  readonly member = signal<NewMember>({ name: '', role: 'Developer' });
  readonly fields = form(this.member, path => text(path.name, 'Squad member name', { min: 2, max: 100, mandatory: true }));

  readonly roles: { value: RoleType; label: string; icon: IconName; description: string }[] = [
    { value: 'Developer', label: 'Developer', icon: 'wrench', description: 'Builds the product' },
    { value: 'QaEngineer', label: 'QA Engineer', icon: 'shield-check', description: 'Tests the product' },
    { value: 'ScrumMaster', label: 'Scrum Master', icon: 'zap', description: 'Runs the sprint' },
    { value: 'Cdl', label: 'CDL', icon: 'award', description: 'Client Delivery Lead' },
    { value: 'ProductOwner', label: 'Product Owner', icon: 'building', description: 'Decides what is built' },
    { value: 'AgileCoach', label: 'Agile Coach', icon: 'target', description: 'Coaches the team' }
  ];

  onSubmit(): void {
    if (this.isSubmitting()) return;

    const error = firstError(this.fields);
    this.validationError.set(error);
    if (error) return;

    this.save.emit({ ...this.member(), name: this.member().name.trim() });
  }
}
