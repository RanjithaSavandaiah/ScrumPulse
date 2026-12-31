import { Component, OnInit, signal, input, output } from '@angular/core';

import { FormField, form } from '@angular/forms/signals';
import { IconComponent, IconName } from '../../../../core/components/icon/icon.component';
import { firstError, numberBetween, text } from '../../../../core/forms/rules';
import { BlockerRequest } from '../../../../core/models/requests';
import { Blocker, BlockerCategory } from '../../../../core/models/scrum.models';
import { injectSaving } from '../../../../core/services/dialog-saves.service';
import { VoiceInputDirective } from '../../../../core/directives/voice-input.directive';

@Component({
  selector: 'app-add-blocker-modal',
  imports: [FormField, IconComponent, VoiceInputDirective],
  templateUrl: './add-blocker-modal.component.html',
  styleUrl: './add-blocker-modal.component.css'
})
export class AddBlockerModalComponent implements OnInit {
  readonly editBlocker = input<Blocker | null>(null);
  readonly close = output<void>();
  readonly save = output<BlockerRequest>();
  readonly delete = output<string>();

  readonly isSubmitting = injectSaving();
  readonly validationError = signal<string | null>(null);

  readonly blocker = signal<BlockerRequest>({
    title: '',
    description: '',
    category: 'ClientClarification',
    slaHoursLimit: 4,
    blockedHours: 0
  });

  readonly fields = form(this.blocker, path => {
    text(path.title, 'Blocker title', { min: 3, max: 250, mandatory: true });
    text(path.description, 'Blocker context', { max: 2000, mandatory: true });
    numberBetween(path.slaHoursLimit, 1, 168, 'SLA limit must be between 1 and 168 hours');
    numberBetween(path.blockedHours, 0, 1000, 'Blocked hours must be between 0 and 1000');
  });

  categories: { value: BlockerCategory; label: string; icon: IconName; description: string }[] = [
    { value: 'ClientClarification', label: 'Client Requirement', icon: 'building', description: 'Awaiting PO clarification' },
    { value: 'TechLeadArchitecture', label: 'Tech Lead / Arch', icon: 'user-check', description: 'Design signoff required' },
    { value: 'EnvironmentAccess', label: 'Environment & Access', icon: 'wrench', description: 'DevOps / KeyVault / CI' },
    { value: 'ThirdPartyApi', label: 'Third-Party Dependency', icon: 'git-merge', description: 'External microservice API' }
  ];

  slaOptions = [
    { hours: 2, label: '2 Hours (High Severity)' },
    { hours: 4, label: '4 Hours (Standard)' },
    { hours: 8, label: '8 Hours (1 Business Day)' },
    { hours: 24, label: '24 Hours (Next Day)' }
  ];

  presets = [
    'Waiting on DB credentials for PostgreSQL staging',
    'Unclear acceptance criteria for OAuth scopes',
    'Third-party payment gateway mock response needed',
    'Azure Kubernetes pipeline deployment failing'
  ];

  ngOnInit(): void {
    const editBlocker = this.editBlocker();
    if (editBlocker) {
      this.blocker.set({
        title: editBlocker.title || '',
        description: editBlocker.description || '',
        category: editBlocker.category || 'ClientClarification',
        slaHoursLimit: editBlocker.slaHoursLimit || 4,
        blockedHours: editBlocker.blockedHours || 0
      });
    }
  }

  applyPreset(preset: string): void {
    this.blocker.update(blocker => ({
      ...blocker,
      title: preset,
      description: 'Needs an answer to keep the sprint on track.'
    }));
  }

  onSubmit(): void {
    if (this.isSubmitting()) return;

    const error = firstError(this.fields);
    this.validationError.set(error);
    if (error) return;

    this.save.emit({ ...this.blocker(), blockedHours: this.blocker().blockedHours || 0 });
  }

  onDelete(): void {
    const editBlocker = this.editBlocker();
    if (editBlocker?.id) {
      this.delete.emit(editBlocker.id);
    }
  }
}
