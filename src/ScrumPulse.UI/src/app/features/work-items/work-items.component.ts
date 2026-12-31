import { Component, computed, inject, linkedSignal, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormField, form } from '@angular/forms/signals';
import { ScrumStateService } from '../../core/services/scrum-state.service';
import { DialogSaves } from '../../core/services/dialog-saves.service';
import { SprintActions, WorkItemActions } from '../../core/state';
import { NotificationService } from '../../core/services/notification.service';
import { IconComponent } from '../../core/components/icon/icon.component';
import { WorkItemCardComponent } from './components/work-item-card/work-item-card.component';
import { AddWorkItemModalComponent, WorkItemForm } from './components/add-work-item-modal/add-work-item-modal.component';
import { QualityGatesModalComponent } from './components/quality-gates-modal/quality-gates-modal.component';
import { SprintBurndownChartComponent } from './components/sprint-burndown-chart/sprint-burndown-chart.component';
import { EditSprintModalComponent } from './components/edit-sprint-modal/edit-sprint-modal.component';
import { EstimationMatrixModalComponent } from './components/estimation-matrix-modal/estimation-matrix-modal.component';
import { ConfigureGatesModalComponent } from './components/configure-gates-modal/configure-gates-modal.component';
import { LinkPullRequestModalComponent } from './components/link-pull-request-modal/link-pull-request-modal.component';
import { PullRequestLink, Sprint, WorkItem } from '../../core/models/scrum.models';
import { TWO_WEEKS_IN_MS, calculateWorkingDays } from '../../core/utils/date-utils';
import { isDeliveryRole } from '../../core/utils/format-utils';
import { RouterLink } from '@angular/router';
import { CORE_PIPES } from '../../core/pipes';
import { DEFAULT_DAILY_WORKING_HOURS } from '../../core/constants/scrum.constants';
import { PersistSelectionDirective } from '../../core/directives/persist-selection.directive';

const HALF_DAY_LEAVE_PORTION = 0.5;
const FULL_DAY_LEAVE_PORTION = 1.0;
const ONE_DECIMAL_PLACE_ROUNDING_FACTOR = 10;
const TWO_DECIMAL_PLACES_ROUNDING_FACTOR = 100;
const MAX_VELOCITY_RATIO_PERCENTAGE = 100;
const ITEMS_PER_PAGE = 50;

@Component({
  selector: 'app-work-items',
  imports: [
    FormField,
    RouterLink,
    IconComponent,
    WorkItemCardComponent,
    AddWorkItemModalComponent,
    QualityGatesModalComponent,
    SprintBurndownChartComponent,
    EditSprintModalComponent,
    EstimationMatrixModalComponent,
    ConfigureGatesModalComponent,
    LinkPullRequestModalComponent,
    ...CORE_PIPES,
    PersistSelectionDirective,
    DatePipe
],
  templateUrl: './work-items.component.html',
  styleUrl: './work-items.component.css'
})
export class WorkItemsComponent {
  state = inject(ScrumStateService);
  private readonly saves = inject(DialogSaves);
  notification = inject(NotificationService);

  readonly showNewItemModal = signal(false);
  readonly showEditSprintModal = signal(false);
  readonly showEstimationMatrixModal = signal<boolean>(false);
  readonly showConfigureGatesModal = signal<boolean>(false);
  readonly selectedSprintForEdit = signal<Sprint | null>(null);
  readonly showBurndownChart = signal(true);

  readonly selectedItemForEdit = signal<WorkItem | null>(null);
  readonly selectedItemForGates = signal<WorkItem | null>(null);
  readonly itemAwaitingPullRequest = signal<WorkItem | null>(null);
  readonly selectedAssigneeId = signal<string>('ALL');
  readonly selectedSprintId = signal<string>('ALL');
  readonly assigneeField = form(this.selectedAssigneeId);
  readonly sprintField = form(this.selectedSprintId);

  readonly currentEffectiveSprint = computed<Sprint | null>(() => {
    const id = this.selectedSprintId();
    if (id && id !== 'ALL') {
      return this.state.sprints().find(sprint => sprint.id === id) || this.state.activeSprint() || null;
    }
    return this.state.activeSprint() || this.state.sprints()[0] || null;
  });

  readonly sprintLeaves = computed(() => {
    const sprint = this.currentEffectiveSprint();
    if (!sprint) return this.state.leaves();
    const start = new Date(sprint.startDate || Date.now());
    const end = new Date(sprint.endDate || (Date.now() + TWO_WEEKS_IN_MS));
    return this.state.leaves().filter(leave => {
      const leaveStart = new Date(leave.startDate);
      const leaveEnd = new Date(leave.endDate);
      return leaveStart <= end && leaveEnd >= start;
    });
  });

  readonly sprintCapacitySummary = computed(() => {
    const sprint = this.currentEffectiveSprint();
    const allMembers = this.state.squadMembers().filter(member => (member.isActive ?? true));
    const devMembers = allMembers.filter(member => (member.role || '').toLowerCase() === 'developer');
    const deliveryMembers = allMembers.filter(member => isDeliveryRole(member.role));
    const targetDevs = devMembers.length > 0 ? devMembers : deliveryMembers;
    const memberCount = targetDevs.length;
    const leaves = this.sprintLeaves().filter(leave => leave.isApproved);

    let totalLeaveDays = 0;
    leaves.forEach(leave => {
      totalLeaveDays += leave.totalDays || (leave.leaveSlot && leave.leaveSlot !== 'FullDay' ? HALF_DAY_LEAVE_PORTION : FULL_DAY_LEAVE_PORTION);
    });

    const start = sprint ? new Date(sprint.startDate || Date.now()) : new Date();
    const end = sprint ? new Date(sprint.endDate || (Date.now() + TWO_WEEKS_IN_MS)) : new Date(Date.now() + TWO_WEEKS_IN_MS);
    const workingDays = calculateWorkingDays(start, end);
    const hoursPerDay = sprint?.dailyWorkingHours && sprint.dailyWorkingHours > 0 ? sprint.dailyWorkingHours : DEFAULT_DAILY_WORKING_HOURS;
    const grossHours = Math.round(workingDays * memberCount * hoursPerDay * ONE_DECIMAL_PLACE_ROUNDING_FACTOR) / ONE_DECIMAL_PLACE_ROUNDING_FACTOR;
    const leaveHours = Math.round(totalLeaveDays * hoursPerDay * TWO_DECIMAL_PLACES_ROUNDING_FACTOR) / TWO_DECIMAL_PLACES_ROUNDING_FACTOR;

    const sprintBlockers = sprint ? this.state.blockers().filter(blocker => blocker.sprintId === sprint.id) : this.state.blockers();
    const blockerHours = Math.round(sprintBlockers.reduce((sum, blocker) => sum + (blocker.blockedHours || 0), 0) * TWO_DECIMAL_PLACES_ROUNDING_FACTOR) / TWO_DECIMAL_PLACES_ROUNDING_FACTOR;
    const netHours = Math.max(0, Math.round((grossHours - leaveHours - blockerHours) * TWO_DECIMAL_PLACES_ROUNDING_FACTOR) / TWO_DECIMAL_PLACES_ROUNDING_FACTOR);

    const sprintItems = sprint ? this.state.workItems().filter(item => item.sprintId === sprint.id) : this.state.workItems();
    const committed = sprint?.committedStoryPoints || sprintItems.reduce((sum, item) => sum + (item.storyPoints || 0), 0) || 0;
    const delivered = sprintItems.filter(item => String(item.status).toLowerCase().includes('done')).reduce((sum, item) => sum + (item.storyPoints || 0), 0);

    return {
      workingDays,
      mCount: memberCount,
      grossHours,
      totalLeaveDays,
      leaveHours,
      blockerHours,
      netHours,
      committed,
      delivered,
      velocityRatio: committed > 0 ? Math.min(MAX_VELOCITY_RATIO_PERCENTAGE, Math.round((delivered / committed) * TWO_DECIMAL_PLACES_ROUNDING_FACTOR)) : 0
    };
  });

  readonly contributingMembers = computed(() => {
    return this.state.squadMembers().filter(member => isDeliveryRole(member.role));
  });

  private readonly sprintItems = computed(() => {
    const sprintFilter = this.selectedSprintId();
    const current = this.state.currentTeam();
    let items = this.state.workItems();

    if (current) {
      const squadId = current.id.toLowerCase().trim();
      const squadMemberIds = new Set(this.state.squadMembers().map(member => member.id.toLowerCase().trim()));
      items = items.filter(item =>
        !item.assigneeId || item.teamId?.toLowerCase().trim() === squadId || squadMemberIds.has(item.assigneeId.toLowerCase().trim())
      );
    }

    return sprintFilter === 'ALL' ? items : items.filter(item => item.sprintId === sprintFilter);
  });

  readonly filteredWorkItems = computed(() => {
    const assigneeFilter = this.selectedAssigneeId();
    const items = this.sprintItems();

    if (assigneeFilter === 'ALL') return items;
    if (assigneeFilter === 'UNASSIGNED') return items.filter(item => !item.assigneeId && !item.assigneeName);
    return items.filter(item => item.assigneeId === assigneeFilter || item.assigneeName?.toLowerCase().includes(assigneeFilter.toLowerCase()));
  });

  /** Drawing hundreds of items takes seconds. */
  private readonly shownCount = linkedSignal({ source: () => [this.selectedSprintId(), this.selectedAssigneeId()], computation: () => ITEMS_PER_PAGE });
  readonly shownWorkItems = computed(() => this.filteredWorkItems().slice(0, this.shownCount()));
  readonly hiddenItemCount = computed(() => this.filteredWorkItems().length - this.shownWorkItems().length);

  showMoreItems(): void {
    this.shownCount.update(count => count + ITEMS_PER_PAGE);
  }

  /** Counted once for all filters. */
  private readonly itemCounts = computed(() => {
    const byMember = new Map<string, number>([['ALL', this.sprintItems().length]]);
    for (const { assigneeId, assigneeName } of this.sprintItems()) {
      const key = assigneeId || (assigneeName ? '' : 'UNASSIGNED');
      byMember.set(key, (byMember.get(key) ?? 0) + 1);
    }

    const bySprint = new Map<string, number>([['ALL', this.state.workItems().length]]);
    for (const { sprintId } of this.state.workItems()) {
      if (sprintId) bySprint.set(sprintId, (bySprint.get(sprintId) ?? 0) + 1);
    }

    return { byMember, bySprint };
  });

  getItemCount(memberId: string): number {
    return this.itemCounts().byMember.get(memberId) ?? 0;
  }

  getSprintItemCount(sprintId: string): number {
    return this.itemCounts().bySprint.get(sprintId) ?? 0;
  }

  onAdvanceStage(event: { item: WorkItem; targetStatus: string }) {
    if (event.targetStatus === 'PrCreated' && !(event.item.prNumber && event.item.prUrl)) {
      this.itemAwaitingPullRequest.set(event.item);
      return;
    }

    this.state.advanceStage(event.item.id, event.targetStatus);
  }

  onLinkPullRequest(item: WorkItem, pullRequest: PullRequestLink) {
    this.saves.closeWhenSaved(
      WorkItemActions.advanceWorkItemStageSuccess,
      () => this.state.advanceStage(item.id, 'PrCreated', pullRequest),
      () => this.itemAwaitingPullRequest.set(null)
    );
  }

  onOpenCreateModal() {
    this.selectedItemForEdit.set(null);
    this.showNewItemModal.set(true);
  }

  onEditItem(item: WorkItem) {
    const isSm = this.state.canEditOrDelete();
    const isDev = this.state.currentRole() === 'Developer';
    const isStory = item.type === 'UserStory';
    if (!isSm && !(isDev && isStory)) {
      return;
    }
    this.selectedItemForEdit.set(item);
    this.showNewItemModal.set(true);
  }

  onCloseItemModal() {
    this.selectedItemForEdit.set(null);
    this.showNewItemModal.set(false);
  }

  onSaveItem(newItem: WorkItemForm): void {
    if (newItem.type === 'UserStory' && !newItem.acceptanceCriteria.trim()) {
      this.notification.showError('Validation Error', 'Acceptance criteria is mandatory to add user story', 'alert-triangle');
      return;
    }

    const combinedDesc = newItem.acceptanceCriteria.trim()
      ? `${newItem.description}\n\n**Acceptance Criteria (DoR):**\n${newItem.acceptanceCriteria}`
      : newItem.description;

    const targetSprint = newItem.sprintId || (this.selectedSprintId() !== 'ALL' ? this.selectedSprintId() : this.state.activeSprint()?.id);

    const item = {
      title: newItem.title.trim(),
      description: combinedDesc,
      type: newItem.type,
      priority: newItem.priority,
      storyPoints: newItem.storyPoints ?? 0,
      estimatedHours: newItem.estimatedHours ? Number(newItem.estimatedHours) : null,
      sprintId: targetSprint || null,
      assigneeId: newItem.assigneeId || null,
      parentKey: newItem.parentKey || null
    };
    const close = () => this.onCloseItemModal();
    const editItem = this.selectedItemForEdit();
    if (editItem) {
      this.saves.closeWhenSaved(WorkItemActions.updateWorkItemSuccess, () => this.state.updateWorkItem(editItem.id, item), close);
    } else {
      this.saves.closeWhenSaved(WorkItemActions.createWorkItemSuccess, () => this.state.createWorkItem(item), close);
    }
  }

  onDeleteItem(id: string) {
    this.state.deleteWorkItem(id);
    this.onCloseItemModal();
  }

  openCreateSprintModal(): void {
    this.selectedSprintForEdit.set(null);
    this.showEditSprintModal.set(true);
  }

  openEditSprintGoal(sprint?: Sprint | null): void {
    const target = sprint || this.currentEffectiveSprint();
    this.selectedSprintForEdit.set(target);
    this.showEditSprintModal.set(true);
  }

  closeSprintModal(): void {
    this.showEditSprintModal.set(false);
    this.selectedSprintForEdit.set(null);
  }

  onSaveSprint(sprintData: Partial<Sprint>): void {
    const { id } = sprintData;
    const close = () => this.closeSprintModal();
    if (id) {
      this.saves.closeWhenSaved(SprintActions.updateSprintSuccess, () => this.state.updateSprint(id, sprintData), close);
    } else {
      this.saves.closeWhenSaved(SprintActions.createSprintSuccess, () => this.state.createSprint(sprintData), close);
    }
  }

  onDeleteSprint(id: string): void {
    this.state.deleteSprint(id);
    if (this.selectedSprintId() === id) {
      this.selectedSprintId.set('ALL');
    }
    this.closeSprintModal();
  }

  onSaveQualityGates(updatedItem: WorkItem) {
    const gates = {
      dorAcceptanceCriteria: updatedItem.dorAcceptanceCriteriaDefined,
      dorDependencies: updatedItem.dorDependenciesIdentified,
      dorWireframe: updatedItem.dorWireframeAvailable,
      dodUnitTests: updatedItem.dodUnitTestsPassed,
      dodPeerReview: updatedItem.dodPeerReviewCompleted,
      dodMergedToMaster: updatedItem.dodMergedToMaster,
      dodStagingVerified: updatedItem.dodStagingVerified,
      customCriteriaChecks: updatedItem.qualityGateResults
    };
    this.saves.closeWhenSaved(
      WorkItemActions.updateQualityGatesSuccess,
      () => this.state.updateQualityGates(updatedItem.id, gates),
      () => this.selectedItemForGates.set(null)
    );
  }
}
