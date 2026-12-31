import { Component, OnInit, signal, input, output } from '@angular/core';

import { FormField, form } from '@angular/forms/signals';
import { IconComponent } from '../../../../core/components/icon/icon.component';
import { firstError, mandatory, numberBetween, text } from '../../../../core/forms/rules';
import { Blocker } from '../../../../core/models/scrum.models';
import { injectSaving } from '../../../../core/services/dialog-saves.service';

@Component({
  selector: 'app-resolve-blocker-modal',
  imports: [FormField, IconComponent],
  templateUrl: './resolve-blocker-modal.component.html',
  styleUrl: './resolve-blocker-modal.component.css'
})
export class ResolveBlockerModalComponent implements OnInit {
  readonly blocker = input.required<Blocker>();
  readonly close = output<void>();
  readonly resolve = output<{
    id: string;
    notes: string;
    blockedHours: number;
}>();

  readonly isSubmitting = injectSaving();
  readonly validationError = signal<string | null>(null);
  readonly resolution = signal({ notes: '', blockedHours: 0 });

  readonly fields = form(this.resolution, path => {
    mandatory(path.notes, 'Resolution notes are mandatory');
    text(path.notes, 'Resolution notes', { max: 2000 });
    numberBetween(path.blockedHours, 0, 1000, 'Blocked hours must be between 0 and 1000');
  });

  presets: string[] = [
    'Requirements clarified with the client',
    'Access was granted',
    'Design approved by the tech lead',
    'The third party has fixed it',
    'Environment works again'
  ];

  ngOnInit(): void {
    const { blockedHours, hoursWaiting } = this.blocker();
    this.fields.blockedHours().value.set(blockedHours || Math.max(0, Math.round(hoursWaiting * 10) / 10 || 0));
  }

  setPreset(preset: string): void {
    this.fields.notes().value.set(preset);
  }

  onConfirm(): void {
    if (this.isSubmitting()) return;

    const error = firstError(this.fields);
    this.validationError.set(error);
    if (error) return;

    const { notes, blockedHours } = this.resolution();
    this.resolve.emit({ id: this.blocker().id, notes: notes.trim(), blockedHours: Number(blockedHours) });
  }
}
