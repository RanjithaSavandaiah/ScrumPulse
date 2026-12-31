import { Component, OnInit, inject, signal, input, output } from '@angular/core';

import { FormField, FormRoot, form } from '@angular/forms/signals';
import { IconComponent } from '../../../../core/components/icon/icon.component';
import { firstError, numberBetween, text } from '../../../../core/forms/rules';
import { TechDebtRequest } from '../../../../core/models/requests';
import { TechDebtItem, TechDebtSeverity, TechDebtStatus } from '../../../../core/models/scrum.models';
import { injectSaving } from '../../../../core/services/dialog-saves.service';
import { ScrumStateService } from '../../../../core/services/scrum-state.service';
import { CORE_PIPES } from '../../../../core/pipes';

@Component({
  selector: 'app-tech-debt-modal',
  imports: [FormField, FormRoot, IconComponent, ...CORE_PIPES],
  templateUrl: './tech-debt-modal.component.html',
  styleUrl: './tech-debt-modal.component.css'
})
export class TechDebtModalComponent implements OnInit {
  readonly techDebt = input<TechDebtItem | null>(null);
  readonly close = output<void>();
  readonly save = output<TechDebtRequest>();
  readonly delete = output<string>();

  state = inject(ScrumStateService);
  readonly isSubmitting = injectSaving();
  readonly validationError = signal<string | null>(null);

  readonly debt = signal({
    title: '',
    description: '',
    severity: 'Medium' as TechDebtSeverity,
    estimatedHours: 8,
    status: 'Identified' as TechDebtStatus,
    payoffSprintId: '',
    assigneeId: ''
  });

  readonly fields = form(this.debt, path => {
    text(path.title, 'Debt title', { min: 3, max: 250, mandatory: true });
    numberBetween(path.estimatedHours, 1, 1000, 'Estimated hours must be between 1 and 1000');
    text(path.description, 'Description', { max: 2000 });
  });

  severities = [
    { value: 'Critical', label: 'Critical' },
    { value: 'High', label: 'High Impact' },
    { value: 'Medium', label: 'Medium Effort' },
    { value: 'Low', label: 'Low / Nice to Have' }
  ];

  statuses = [
    { value: 'Identified', label: 'Identified' },
    { value: 'InProgress', label: 'In Progress' },
    { value: 'Resolved', label: 'Resolved' }
  ];

  ngOnInit(): void {
    const techDebt = this.techDebt();
    if (techDebt) {
      this.debt.set({
        title: techDebt.title || '',
        description: techDebt.description || '',
        severity: techDebt.severity || 'Medium',
        estimatedHours: techDebt.estimatedHours || 8,
        status: techDebt.status || 'Identified',
        payoffSprintId: techDebt.payoffSprintId || '',
        assigneeId: techDebt.assigneeId || ''
      });
    }
  }

  onSubmit(): void {
    if (this.isSubmitting()) return;

    const error = firstError(this.fields);
    this.validationError.set(error);
    if (error) return;

    const debt = this.debt();
    this.save.emit({
      ...debt,
      title: debt.title.trim(),
      description: debt.description.trim(),
      payoffSprintId: debt.payoffSprintId || null,
      assigneeId: debt.assigneeId || null
    });
  }

  onDelete(): void {
    const techDebt = this.techDebt();
    if (techDebt?.id) {
      this.delete.emit(techDebt.id);
    }
  }
}
