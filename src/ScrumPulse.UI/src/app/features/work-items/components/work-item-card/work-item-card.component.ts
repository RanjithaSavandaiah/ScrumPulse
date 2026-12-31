import { Component, inject, input, output } from '@angular/core';
import { DatePipe } from '@angular/common';
import { IconComponent } from '../../../../core/components/icon/icon.component';
import { PriorityLevel, WorkItem, WorkItemStatus, WorkItemType } from '../../../../core/models/scrum.models';
import { ScrumStateService } from '../../../../core/services/scrum-state.service';

const STATUS_LABELS: Record<WorkItemStatus, string> = {
  Backlog: 'Backlog',
  InProgress: 'In Progress',
  PrCreated: 'PR Created',
  PrApproved: 'PR Approved',
  Merged: 'Merged to Master',
  InQa: 'In QA Testing',
  Done: 'Done'
};

const TYPE_COLORS: Record<WorkItemType, string> = {
  UserStory: 'var(--secondary-text)',
  Bug: 'var(--danger-text)',
  TaskPbi: 'var(--purple-text)',
  TechDebtSpike: 'var(--warning-text)'
};

const PRIORITY_COLORS: Record<PriorityLevel, string> = {
  Low: 'var(--text-muted)',
  Medium: 'var(--secondary-text)',
  High: 'var(--warning-text)',
  Critical: 'var(--danger-text)'
};

@Component({
  selector: 'app-work-item-card',
  imports: [IconComponent, DatePipe],
  templateUrl: './work-item-card.component.html',
  styleUrl: './work-item-card.component.css'
})
export class WorkItemCardComponent {
  state = inject(ScrumStateService);

  readonly item = input.required<WorkItem>();
  readonly advanceStage = output<{
    item: WorkItem;
    targetStatus: string;
}>();
  readonly openGates = output<WorkItem>();
  readonly editItem = output<WorkItem>();

  canEditItem(item: WorkItem): boolean {
    return this.state.canEditOrDelete() || (this.state.currentRole() === 'Developer' && item.type === 'UserStory');
  }

  getAssigneeName(item: WorkItem): string {
    const member = item.assigneeId ? this.state.members().find(candidate => candidate.id === item.assigneeId) : undefined;
    return member?.name || item.assigneeName || 'Unassigned';
  }

  getStatusLabel(status: WorkItemStatus): string {
    return STATUS_LABELS[status];
  }

  getTypeColor(type: WorkItemType): string {
    return TYPE_COLORS[type];
  }

  getPriorityColor(priority: PriorityLevel): string {
    return PRIORITY_COLORS[priority];
  }

  getStepLatencyText(item: WorkItem, stepNumber: number): string {
    const isDone = item.status === 'Done' || !!item.completedAtUtc;
    const describe = (isFinished: boolean, hours: number | undefined, unit: string, isActive = false) =>
      isFinished ? `${hours ?? 0}h ${unit}` : isActive ? 'Active' : 'Pending';

    switch (stepNumber) {
      case 1: return describe(!!item.pickedUpAtUtc, item.pickupLatencyHours, 'latency');
      case 2: return describe(!!item.prCreatedAtUtc, item.devCycleTimeHours, 'dev', item.status === 'InProgress');
      case 3: return describe(!!item.prApprovedAtUtc, item.prReviewLatencyHours, 'review', item.status === 'PrCreated');
      case 4: return describe(!!item.prMergedAtUtc, item.prMergeLatencyHours, 'merge', item.status === 'PrApproved');
      case 5: return describe(isDone, item.qaTestingLatencyHours, 'testing', !!item.qaStartedAtUtc || item.status === 'InQa' || item.status === 'Merged');
      case 6: return describe(isDone, item.totalCycleTimeHours, 'total');
      default: return 'Pending';
    }
  }
}
