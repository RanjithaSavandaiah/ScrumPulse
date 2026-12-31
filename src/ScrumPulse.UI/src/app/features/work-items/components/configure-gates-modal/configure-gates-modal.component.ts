import { Component, OnInit, inject, signal, input, output } from '@angular/core';

import { FormField, form } from '@angular/forms/signals';
import { IconComponent } from '../../../../core/components/icon/icon.component';
import { NotificationService } from '../../../../core/services/notification.service';
import { DEFAULT_DOD_CRITERIA, DEFAULT_DOR_CRITERIA } from '../../../../core/constants/quality-gate-defaults';
import { ScrumStateService } from '../../../../core/services/scrum-state.service';
import { QualityGateCriterion, Team } from '../../../../core/models/scrum.models';

@Component({
  selector: 'app-configure-gates-modal',
  imports: [FormField, IconComponent],
  templateUrl: './configure-gates-modal.component.html',
  styleUrl: './configure-gates-modal.component.css'
})
export class ConfigureGatesModalComponent implements OnInit {
  readonly team = input.required<Team>();
  readonly close = output<void>();
  readonly saved = output<Team>();

  private state = inject(ScrumStateService);
  private notification = inject(NotificationService);

  readonly activeGateTab = signal<'dor' | 'dod'>('dor');
  readonly dorList = signal<QualityGateCriterion[]>([]);
  readonly dodList = signal<QualityGateCriterion[]>([]);

  readonly newCriterionLabel = signal<string>('');
  readonly newCriterionDesc = signal<string>('');
  readonly newCriterionRequired = signal<boolean>(true);

  readonly labelField = form(this.newCriterionLabel);
  readonly descriptionField = form(this.newCriterionDesc);
  readonly requiredField = form(this.newCriterionRequired);

  readonly isSubmitting = signal<boolean>(false);
  readonly errorMessage = signal<string | null>(null);

  ngOnInit(): void {
    const team = this.team();
    const dor = team.dorCriteria && team.dorCriteria.length > 0
      ? team.dorCriteria.map(criterion => ({ ...criterion }))
      : DEFAULT_DOR_CRITERIA.map(criterion => ({ ...criterion }));

    const teamValue = this.team();
    const dod = teamValue.dodCriteria && teamValue.dodCriteria.length > 0
      ? teamValue.dodCriteria.map(criterion => ({ ...criterion }))
      : DEFAULT_DOD_CRITERIA.map(criterion => ({ ...criterion }));

    this.dorList.set(dor);
    this.dodList.set(dod);
  }

  addCriterion(): void {
    const label = this.newCriterionLabel().trim();
    if (!label) {
      this.errorMessage.set('Please provide a criteria description.');
      return;
    }
    if (label.length < 2) {
      this.errorMessage.set('Criteria description must be at least 2 characters.');
      return;
    }
    if (label.length > 200) {
      this.errorMessage.set('Criteria description cannot exceed 200 characters.');
      return;
    }

    const description = this.newCriterionDesc().trim();
    if (description.length > 500) {
      this.errorMessage.set('Criteria notes cannot exceed 500 characters.');
      return;
    }

    const tab = this.activeGateTab();
    const newId = `${tab}-${Date.now()}`;
    const item: QualityGateCriterion = {
      id: newId,
      label,
      description: description || undefined,
      isRequired: this.newCriterionRequired()
    };

    if (tab === 'dor') {
      this.dorList.update(list => [...list, item]);
    } else {
      this.dodList.update(list => [...list, item]);
    }

    this.newCriterionLabel.set('');
    this.newCriterionDesc.set('');
    this.newCriterionRequired.set(true);
    this.errorMessage.set(null);
  }

  removeCriterion(tab: 'dor' | 'dod', index: number): void {
    if (tab === 'dor') {
      if (this.dorList().length <= 1) {
        this.errorMessage.set('At least one Definition of Ready criterion must remain.');
        return;
      }
      this.dorList.update(list => list.filter((_, position) => position !== index));
    } else {
      if (this.dodList().length <= 1) {
        this.errorMessage.set('At least one Definition of Done criterion must remain.');
        return;
      }
      this.dodList.update(list => list.filter((_, position) => position !== index));
    }
    this.errorMessage.set(null);
  }

  moveUp(tab: 'dor' | 'dod', index: number): void {
    if (index <= 0) return;
    const target = tab === 'dor' ? this.dorList : this.dodList;
    target.update(list => {
      const copy = [...list];
      const temp = copy[index - 1];
      copy[index - 1] = copy[index];
      copy[index] = temp;
      return copy;
    });
  }

  moveDown(tab: 'dor' | 'dod', index: number): void {
    const target = tab === 'dor' ? this.dorList : this.dodList;
    if (index >= target().length - 1) return;
    target.update(list => {
      const copy = [...list];
      const temp = copy[index + 1];
      copy[index + 1] = copy[index];
      copy[index] = temp;
      return copy;
    });
  }

  toggleRequired(criterion: QualityGateCriterion): void {
    criterion.isRequired = !criterion.isRequired;
  }

  resetToDefaults(): void {
    if (this.activeGateTab() === 'dor') {
      this.dorList.set(DEFAULT_DOR_CRITERIA.map(criterion => ({ ...criterion })));
    } else {
      this.dodList.set(DEFAULT_DOD_CRITERIA.map(criterion => ({ ...criterion })));
    }
    this.errorMessage.set(null);
    this.notification.showInfo('Criteria reset', `Reset ${this.activeGateTab().toUpperCase()} criteria to recommended agile defaults.`, 'rotate-ccw');
  }

  onSave(): void {
    if (this.dorList().length === 0) {
      this.errorMessage.set('Please include at least one Definition of Ready criterion.');
      return;
    }
    if (this.dodList().length === 0) {
      this.errorMessage.set('Please include at least one Definition of Done criterion.');
      return;
    }

    this.isSubmitting.set(true);
    this.errorMessage.set(null);

    this.state.configureTeamQualityGates(this.team().id, this.dorList(), this.dodList()).subscribe({
      next: updatedTeam => {
        this.isSubmitting.set(false);
        this.notification.showSuccess(
          'Quality gates saved',
          `DoR and DoD standards saved for ${updatedTeam.name}.`,
          'shield-check'
        );
        this.saved.emit(updatedTeam);
        this.close.emit();
      },
      error: error => {
        this.isSubmitting.set(false);
        this.errorMessage.set(error.message);
      }
    });
  }
}
