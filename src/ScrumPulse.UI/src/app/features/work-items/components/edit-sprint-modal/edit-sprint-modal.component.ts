import { Component, OnInit, computed, inject, input, output, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormField, FormRoot, form, required } from '@angular/forms/signals';
import { IconComponent } from '../../../../core/components/icon/icon.component';
import { firstError, notBefore, numberBetween, text } from '../../../../core/forms/rules';
import { Sprint } from '../../../../core/models/scrum.models';
import { injectSaving } from '../../../../core/services/dialog-saves.service';
import { ScrumStateService } from '../../../../core/services/scrum-state.service';
import { EstimationMatrixModalComponent } from '../estimation-matrix-modal/estimation-matrix-modal.component';

import { ConfirmModalComponent } from '../../../../core/components/confirm-modal/confirm-modal.component';
import { TWO_WEEKS_IN_MS, calculateWorkingDays } from '../../../../core/utils/date-utils';
import { isDeliveryRole } from '../../../../core/utils/format-utils';
import { DEFAULT_DAILY_WORKING_HOURS, DEFAULT_FOCUS_FACTOR } from '../../../../core/constants/scrum.constants';
import { CORE_PIPES } from '../../../../core/pipes';

const HALF_DAY_LEAVE_PORTION = 0.5;
const FULL_DAY_LEAVE_PORTION = 1.0;
const ONE_DECIMAL_PLACE_ROUNDING_FACTOR = 10;
const TWO_DECIMAL_PLACES_ROUNDING_FACTOR = 100;

@Component({
  selector: 'app-edit-sprint-modal',
  imports: [FormField, FormRoot, IconComponent, EstimationMatrixModalComponent, ConfirmModalComponent, ...CORE_PIPES, DatePipe],
  templateUrl: './edit-sprint-modal.component.html',
  styleUrl: './edit-sprint-modal.component.css'
})
export class EditSprintModalComponent implements OnInit {
  state = inject(ScrumStateService);
  readonly isSubmitting = injectSaving();
  readonly validationError = signal<string | null>(null);

  readonly sprint = input<Sprint | null>(null);
  readonly close = output<void>();
  readonly save = output<Partial<Sprint>>();
  readonly delete = output<string>();

  readonly plan = signal({
    name: '',
    goal: '',
    startDate: new Date().toISOString().split('T')[0],
    endDate: new Date(Date.now() + TWO_WEEKS_IN_MS).toISOString().split('T')[0],
    dailyWorkingHours: DEFAULT_DAILY_WORKING_HOURS,
    committedStoryPoints: 0,
    committedHours: 0,
    isActive: true
  });

  readonly fields = form(this.plan, path => {
    text(path.name, 'Sprint name', { min: 3, max: 100, mandatory: true });
    text(path.goal, 'Sprint goal', { max: 500 });
    required(path.startDate, { message: 'Start date is mandatory' });
    required(path.endDate, { message: 'End date is mandatory' });
    notBefore(path.endDate, path.startDate, 'End date cannot be earlier than start date');
    numberBetween(path.dailyWorkingHours, 1, 24, 'Daily working hours must be between 1 and 24');
    numberBetween(path.committedStoryPoints, 0, 500, 'Committed story points must be between 0 and 500');
  });

  hoursPerPointRatio: number = DEFAULT_DAILY_WORKING_HOURS;
  targetMode: 'storyPoints' | 'hours' = 'storyPoints';
  showMatrixModal: boolean = false;
  capacityCalculationSummary: string | null = null;

  readonly showDeleteConfirm = signal<boolean>(false);

  readonly rosterDeveloperCount = computed(() => {
    const all = this.state.squadMembers().filter(member => (member.isActive ?? true));
    const developers = all.filter(member => (member.role || '').toLowerCase() === 'developer');
    if (developers.length > 0) return developers.length;
    return all.filter(member => isDeliveryRole(member.role)).length;
  });

  get calculatedWorkingDays(): number {
    return calculateWorkingDays(this.plan().startDate, this.plan().endDate);
  }

  get isInvalidDateRange(): boolean {
    if (!this.plan().startDate || !this.plan().endDate) return false;
    return new Date(this.plan().endDate) < new Date(this.plan().startDate);
  }

  get canSubmit(): boolean {
    return this.fields().valid();
  }

  onStartDateChange(): void {
    if (this.plan().startDate && this.plan().endDate) {
      if (new Date(this.plan().endDate) < new Date(this.plan().startDate)) {
        // Two weeks
        const start = new Date(this.plan().startDate);
        const end = new Date(start.getTime() + TWO_WEEKS_IN_MS);
        this.fields.endDate().value.set(end.toISOString().split('T')[0]);
      }
    }
  }

  ngOnInit(): void {
    const sprint = this.sprint();
    if (sprint) {
      this.fields.name().value.set(sprint.name || '');
      this.fields.goal().value.set(sprint.goal || '');
      this.fields.startDate().value.set(sprint.startDate ? new Date(sprint.startDate).toISOString().split('T')[0] : this.plan().startDate);
      this.fields.endDate().value.set(sprint.endDate ? new Date(sprint.endDate).toISOString().split('T')[0] : this.plan().endDate);
      this.fields.dailyWorkingHours().value.set(sprint.dailyWorkingHours || DEFAULT_DAILY_WORKING_HOURS);
      this.hoursPerPointRatio = this.plan().dailyWorkingHours;
      this.fields.committedStoryPoints().value.set(sprint.committedStoryPoints || 0);
      this.fields.committedHours().value.set(Math.round(this.plan().committedStoryPoints * this.hoursPerPointRatio));
      this.fields.isActive().value.set(sprint.isActive ?? true);
    } else {
      this.fields.dailyWorkingHours().value.set(DEFAULT_DAILY_WORKING_HOURS);
      this.hoursPerPointRatio = this.plan().dailyWorkingHours;
      this.fields.committedHours().value.set(Math.round(this.plan().committedStoryPoints * this.hoursPerPointRatio));
    }
  }

  setDailyHours(hours: number): void {
    this.fields.dailyWorkingHours().value.set(hours);
    this.hoursPerPointRatio = hours;
    if (this.targetMode === 'storyPoints') {
      this.onPointsChange();
    } else {
      this.onHoursChange();
    }
    if (this.capacityCalculationSummary) {
      this.autoCalculateFromCapacity();
    }
  }

  onDailyHoursChange(): void {
    if (this.plan().dailyWorkingHours > 0) {
      this.hoursPerPointRatio = this.plan().dailyWorkingHours;
      if (this.targetMode === 'storyPoints') {
        this.onPointsChange();
      } else {
        this.onHoursChange();
      }
    }
    if (this.capacityCalculationSummary) {
      this.autoCalculateFromCapacity();
    }
  }

  onPointsChange(): void {
    const points = Math.max(1, this.plan().committedStoryPoints || 1);
    this.fields.committedHours().value.set(Math.round(points * this.hoursPerPointRatio));
  }

  onHoursChange(): void {
    const hours = Math.max(1, this.plan().committedHours || 1);
    this.fields.committedStoryPoints().value.set(Math.max(1, Math.round(hours / this.hoursPerPointRatio)));
  }

  onRatioChange(): void {
    if (this.targetMode === 'storyPoints') {
      this.onPointsChange();
    } else {
      this.onHoursChange();
    }
  }

  setTargetMode(mode: 'storyPoints' | 'hours'): void {
    this.targetMode = mode;
    if (mode === 'storyPoints') {
      this.onPointsChange();
    } else {
      this.onHoursChange();
    }
  }

  autoCalculateFromCapacity(): void {
    const start = new Date(this.plan().startDate || Date.now());
    const end = new Date(this.plan().endDate || (Date.now() + TWO_WEEKS_IN_MS));
    const workingDays = this.calculatedWorkingDays;
    const hoursPerDay = this.plan().dailyWorkingHours > 0 ? this.plan().dailyWorkingHours : DEFAULT_DAILY_WORKING_HOURS;

    const allMembers = this.state.squadMembers().filter(member => (member.isActive ?? true));
    const devMembers = allMembers.filter(member => (member.role || '').toLowerCase() === 'developer');
    const deliveryMembers = allMembers.filter(member => isDeliveryRole(member.role));

    const activeDevs = devMembers.length > 0 ? devMembers : deliveryMembers;
    const memberCount = activeDevs.length;

    if (memberCount === 0) {
      this.capacityCalculationSummary = 'No active developers found. Add them on the Team Roster to calculate the capacity of the sprint.';
      return;
    }

    const leaves = this.state.leaves();
    const relevantLeaves = leaves.filter(leave => {
      if (!leave.isApproved) return false;
      const leaveStart = new Date(leave.startDate);
      const leaveEnd = new Date(leave.endDate);
      return leaveStart <= end && leaveEnd >= start;
    });

    let totalLeaveDays = 0;
    for (const member of activeDevs) {
      const memberLeaves = relevantLeaves.filter(leave => leave.teamMemberId === member.id);
      for (const memberLeave of memberLeaves) {
        const leavePortion = memberLeave.totalDays || (memberLeave.leaveSlot && memberLeave.leaveSlot !== 'FullDay' ? HALF_DAY_LEAVE_PORTION : FULL_DAY_LEAVE_PORTION);
        totalLeaveDays += leavePortion;
      }
    }

    const grossHours = Math.round(workingDays * memberCount * hoursPerDay * ONE_DECIMAL_PLACE_ROUNDING_FACTOR) / ONE_DECIMAL_PLACE_ROUNDING_FACTOR;
    const leaveHoursDeducted = Math.round(totalLeaveDays * hoursPerDay * TWO_DECIMAL_PLACES_ROUNDING_FACTOR) / TWO_DECIMAL_PLACES_ROUNDING_FACTOR;
    const netAvailableHours = Math.max(0, Math.round((grossHours - leaveHoursDeducted) * TWO_DECIMAL_PLACES_ROUNDING_FACTOR) / TWO_DECIMAL_PLACES_ROUNDING_FACTOR);
    const productiveFocusHours = Math.round(netAvailableHours * DEFAULT_FOCUS_FACTOR); // focus factor
    const suggestedPoints = Math.max(1, Math.round(productiveFocusHours / this.hoursPerPointRatio));

    this.fields.committedHours().value.set(productiveFocusHours);
    this.fields.committedStoryPoints().value.set(suggestedPoints);

    this.capacityCalculationSummary = `Calculated for ${memberCount} developer${memberCount === 1 ? '' : 's'} from Team Roster across ${workingDays} working days (@ ${hoursPerDay}h/day): ${grossHours}h gross - ${leaveHoursDeducted}h leave (${totalLeaveDays}d) = ${netAvailableHours}h net × 70% focus = ${productiveFocusHours}h (${suggestedPoints} SP).`;
  }

  onSelectMatrixEstimation(event: { points: number; hours: number }): void {
    this.fields.committedStoryPoints().value.set(event.points);
    this.fields.committedHours().value.set(Math.round(event.points * this.hoursPerPointRatio));
    this.showMatrixModal = false;
  }

  onSubmit(): void {
    if (this.isSubmitting()) return;

    const error = firstError(this.fields);
    this.validationError.set(error);
    if (error) return;

    const plan = this.plan();
    // Hours are converted into points.
    const pointsFromHours = plan.committedHours > 0 ? Math.max(1, Math.round(plan.committedHours / this.hoursPerPointRatio)) : 0;
    const id = this.sprint()?.id;

    this.save.emit({
      ...(id ? { id } : {}),
      name: plan.name.trim(),
      goal: plan.goal.trim(),
      startDate: new Date(plan.startDate).toISOString(),
      endDate: new Date(plan.endDate).toISOString(),
      committedStoryPoints: plan.committedStoryPoints || pointsFromHours,
      isActive: plan.isActive,
      dailyWorkingHours: plan.dailyWorkingHours
    });
  }

  onDelete(): void {
    if (this.sprint()?.id) {
      this.showDeleteConfirm.set(true);
    }
  }

  onConfirmDeleteSprint(): void {
    const sprint = this.sprint();
    if (sprint?.id) {
      this.delete.emit(sprint.id);
      this.showDeleteConfirm.set(false);
    }
  }

  onCancelDeleteSprint(): void {
    this.showDeleteConfirm.set(false);
  }
}
