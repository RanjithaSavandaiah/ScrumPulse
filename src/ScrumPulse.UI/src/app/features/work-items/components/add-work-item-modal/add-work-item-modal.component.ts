import { Component, OnInit, computed, inject, signal, input, output } from '@angular/core';

import { FormField, form } from '@angular/forms/signals';
import { IconComponent, IconName } from '../../../../core/components/icon/icon.component';
import { firstError, mandatory, numberBetween, text } from '../../../../core/forms/rules';
import { ConfirmModalComponent } from '../../../../core/components/confirm-modal/confirm-modal.component';
import { PriorityLevel, Sprint, TeamMember, WorkItem, WorkItemType } from '../../../../core/models/scrum.models';
import { injectSaving } from '../../../../core/services/dialog-saves.service';
import { ScrumStateService } from '../../../../core/services/scrum-state.service';
import { EstimationMatrixModalComponent } from '../estimation-matrix-modal/estimation-matrix-modal.component';
import { isDeliveryRole } from '../../../../core/utils/format-utils';

import { CORE_PIPES } from '../../../../core/pipes';

/** Acceptance criteria are stored in the description. */
export interface WorkItemForm {
  title: string;
  description: string;
  acceptanceCriteria: string;
  type: WorkItemType;
  priority: PriorityLevel;
  storyPoints: number;
  estimatedHours: number | null;
  assigneeId: string;
  sprintId: string;
  parentKey: string;
}

@Component({
  selector: 'app-add-work-item-modal',
  imports: [FormField, IconComponent, ConfirmModalComponent, EstimationMatrixModalComponent, ...CORE_PIPES],
  templateUrl: './add-work-item-modal.component.html',
  styleUrl: './add-work-item-modal.component.css'
})
export class AddWorkItemModalComponent implements OnInit {
  state = inject(ScrumStateService);
  readonly isSubmitting = injectSaving();
  readonly showDeleteConfirm = signal(false);
  readonly validationError = signal<string | null>(null);

  get isUserStory(): boolean {
    return this.item().type === 'UserStory';
  }

  get isAcceptanceCriteriaMissing(): boolean {
    return this.isUserStory && !this.item().acceptanceCriteria.trim();
  }

  readonly editItem = input<WorkItem | null>(null);
  readonly members = input<TeamMember[]>([]);
  readonly sprints = input<Sprint[]>([]);
  readonly defaultSprintId = input<string>('');
  readonly close = output<void>();
  readonly delete = output<string>();
  readonly save = output<WorkItemForm>();

  readonly item = signal<WorkItemForm>({
    title: '',
    description: '',
    acceptanceCriteria: '',
    type: 'UserStory',
    priority: 'Medium',
    storyPoints: 3,
    estimatedHours: 12,
    assigneeId: '',
    sprintId: '',
    parentKey: ''
  });

  readonly fields = form(this.item, path => {
    text(path.title, 'Work item title', { min: 3, max: 250, mandatory: true });
    text(path.description, 'Description', { max: 4000 });
    mandatory(
      path.acceptanceCriteria,
      'Acceptance criteria is mandatory to add user story',
      ({ valueOf }) => valueOf(path.type) === 'UserStory'
    );
    numberBetween(path.storyPoints, 0, 100, 'Story points must be between 0 and 100');
    numberBetween(path.estimatedHours, 0, 1000, 'Estimated hours must be between 0 and 1000');
  });

  showMatrixModal: boolean = false;

  readonly fibonacciHints: Record<number, { range: string; description: string }> = {
    0: { range: '< 1h', description: 'A text or a setting' },
    1: { range: '1–4h', description: 'A small fix' },
    2: { range: '4–8h', description: 'About a day' },
    3: { range: '8–16h', description: 'A story with UI and API' },
    5: { range: '16–24h', description: 'Several parts' },
    8: { range: '24–40h', description: 'Large, with unknowns' },
    13: { range: '>40h', description: 'Too large, split it' }
  };

  ngOnInit(): void {
    const editItem = this.editItem();
    const defaultSprintId = this.defaultSprintId();
    if (editItem) {
      let description = editItem.description || '';
      let acceptanceCriteria = '';
      const dorMarker = '**Acceptance Criteria (DoR):**\n';
      const dorIndex = description.indexOf(dorMarker);
      if (dorIndex !== -1) {
        acceptanceCriteria = description.substring(dorIndex + dorMarker.length).trim();
        description = description.substring(0, dorIndex).trim();
      }

      this.item.set({
        title: editItem.title || '',
        description: description,
        acceptanceCriteria: acceptanceCriteria,
        type: editItem.type || 'UserStory',
        priority: editItem.priority || 'Medium',
        storyPoints: editItem.storyPoints ?? 3,
        estimatedHours: editItem.estimatedHours ?? null,
        assigneeId: editItem.assigneeId || '',
        sprintId: editItem.sprintId || '',
        parentKey: editItem.parentKey || ''
      });
    } else if (defaultSprintId) {
      this.fields.sprintId().value.set(defaultSprintId);
    } else if (this.state.activeSprint()) {
      this.fields.sprintId().value.set(this.state.activeSprint()!.id);
    }
  }

  selectStoryPoints(points: number): void {
    this.fields.storyPoints().value.set(points);
    if (this.item().estimatedHours === null || this.item().estimatedHours === 0) {
      const defaultHourMap: Record<number, number> = {
        0: 0.5,
        1: 2,
        2: 6,
        3: 12,
        5: 20,
        8: 32,
        13: 40
      };
      this.fields.estimatedHours().value.set(defaultHourMap[points] ?? (points * 4));
    }
  }

  onApplyMatrixEstimation(event: { points: number; hours: number }): void {
    this.fields.storyPoints().value.set(event.points);
    this.fields.estimatedHours().value.set(event.hours);
    this.showMatrixModal = false;
  }

  get availableSprints(): Sprint[] {
    return this.sprints().length > 0 ? this.sprints() : this.state.sprints();
  }

  get teamMembers(): TeamMember[] {
    const list = this.members().length > 0 ? this.members() : this.state.squadMembers();
    return list.filter(member => isDeliveryRole(member.role));
  }

  /** Stories and bugs, because those are what tasks belong to. */
  readonly possibleParents = computed(() => this.state.workItems().filter(candidate =>
    (candidate.type === 'UserStory' || candidate.type === 'Bug') && candidate.id !== this.editItem()?.id));

  itemTypes: { value: WorkItemType; label: string; icon: IconName; description: string }[] = [
    { value: 'UserStory', label: 'User Story', icon: 'book-open', description: 'Something a user needs' },
    { value: 'Bug', label: 'Bug Fix', icon: 'shield-alert', description: 'Something that is broken' },
    { value: 'TaskPbi', label: 'Tech Task', icon: 'wrench', description: 'Technical work' }
  ];

  priorities: { value: PriorityLevel; label: string; color: string }[] = [
    { value: 'Critical', label: 'Critical', color: 'var(--danger-text)' },
    { value: 'High', label: 'High', color: 'var(--warning-text)' },
    { value: 'Medium', label: 'Medium', color: 'var(--secondary-text)' },
    { value: 'Low', label: 'Low', color: 'var(--text-secondary)' }
  ];

  pointOptions = [0, 1, 2, 3, 5, 8, 13];
  hourOptions = [0, 2, 4, 8, 16, 24, 40];

  onSubmit(): void {
    if (this.isSubmitting()) return;

    const error = firstError(this.fields);
    this.validationError.set(error);
    if (error) return;

    this.save.emit(this.item());
  }

  onDeletePrompt(): void {
    this.showDeleteConfirm.set(true);
  }

  onConfirmDelete(): void {
    this.showDeleteConfirm.set(false);
    const editItem = this.editItem();
    if (editItem?.id) {
      this.delete.emit(editItem.id);
    }
  }

  onCancelDelete(): void {
    this.showDeleteConfirm.set(false);
  }
}
