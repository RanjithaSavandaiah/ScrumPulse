import { Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormField, form } from '@angular/forms/signals';
import { ScrumStateService } from '../../core/services/scrum-state.service';
import { DialogSaves } from '../../core/services/dialog-saves.service';
import { LeaveActions } from '../../core/state';
import { IconComponent } from '../../core/components/icon/icon.component';
import { LeaveRequest } from '../../core/models/requests';
import { TeamLeave } from '../../core/models/scrum.models';
import { BookLeaveModalComponent } from './components/book-leave-modal/book-leave-modal.component';
import { PublicHolidaysComponent } from './components/public-holidays/public-holidays.component';

import { ConfirmModalComponent } from '../../core/components/confirm-modal/confirm-modal.component';
import { generateCalendarYearMonths, isLeaveInPeriod, SelectOption } from '../../core/utils/date-utils';
import { CORE_PIPES } from '../../core/pipes';
import { DEFAULT_DAILY_WORKING_HOURS } from '../../core/constants/scrum.constants';

@Component({
  selector: 'app-capacity',
  imports: [FormField, IconComponent, BookLeaveModalComponent, PublicHolidaysComponent, ConfirmModalComponent, ...CORE_PIPES, DatePipe],
  templateUrl: './capacity.component.html',
  styleUrl: './capacity.component.css'
})
export class CapacityComponent {
  state = inject(ScrumStateService);
  private readonly saves = inject(DialogSaves);

  readonly showLeaveModal = signal(false);
  readonly selectedEditLeave = signal<TeamLeave | null>(null);
  readonly leaveToDelete = signal<TeamLeave | null>(null);

  constructor() {
    // Reads the leave too, so the summary follows changes.
    effect(() => {
      const sprintId = this.state.activeSprint()?.id;
      this.state.leaves();
      untracked(() => this.state.loadSprintCapacity(sprintId));
    });
  }

  Math = Math;
  get sprintDailyHours(): number {
    return this.state.activeSprint()?.dailyWorkingHours || DEFAULT_DAILY_WORKING_HOURS;
  }

  currentYear = new Date().getFullYear();
  /** Not the current year, because in December that hides the leave of next week. */
  readonly selectedPeriod = signal<string>('ALL');
  readonly customStartDate = signal<string>('');
  readonly customEndDate = signal<string>('');
  readonly selectedMemberId = signal<string>('ALL');

  readonly periodField = form(this.selectedPeriod);
  readonly startField = form(this.customStartDate);
  readonly endField = form(this.customEndDate);
  readonly memberField = form(this.selectedMemberId);

  currentYearMonths: SelectOption<string>[] = generateCalendarYearMonths(this.currentYear);
  nextYearMonths: SelectOption<string>[] = generateCalendarYearMonths(this.currentYear + 1);
  previousYearMonths: SelectOption<string>[] = generateCalendarYearMonths(this.currentYear - 1);

  onPeriodChange(value: string): void {
    this.selectedPeriod.set(value);
    if (value === 'CUSTOM') {
      if (!this.customStartDate() && !this.customEndDate()) {
        const now = new Date();
        const year = now.getFullYear();
        const month = String(now.getMonth() + 1).padStart(2, '0');
        const lastDay = new Date(year, now.getMonth() + 1, 0).getDate();
        this.customStartDate.set(`${year}-${month}-01`);
        this.customEndDate.set(`${year}-${month}-${String(lastDay).padStart(2, '0')}`);
      }
    }
  }

  /** reset() also clears the inputs. With set(), an input that has just appeared writes its old date back. */
  clearCustomDates(): void {
    this.startField().reset('');
    this.endField().reset('');
  }

  readonly filteredLeaves = computed(() => {
    let list = this.state.leaves();
    const current = this.state.currentTeam();
    if (current && this.state.squadMembers().length > 0) {
      const squadMemberIds = new Set(this.state.squadMembers().map(member => member.id.toLowerCase().trim()));
      const squadMemberNames = new Set(this.state.squadMembers().map(member => member.name.toLowerCase().trim()));
      list = list.filter(leave =>
        (leave.teamMemberId && squadMemberIds.has(leave.teamMemberId.toLowerCase().trim())) ||
        (leave.teamMemberName && squadMemberNames.has(leave.teamMemberName.toLowerCase().trim()))
      );
    }

    if (this.selectedMemberId() !== 'ALL') {
      list = list.filter(leave => leave.teamMemberId === this.selectedMemberId());
    }

    if (this.selectedPeriod() !== 'ALL') {
      list = list.filter(leave =>
        isLeaveInPeriod(leave, this.selectedPeriod(), this.customStartDate(), this.customEndDate())
      );
    }

    return list;
  });

  openCreateLeave(): void {
    this.selectedEditLeave.set(null);
    this.showLeaveModal.set(true);
  }

  openEditLeave(leave: TeamLeave): void {
    if (!this.state.canEditOrDelete()) return;
    this.selectedEditLeave.set(leave);
    this.showLeaveModal.set(true);
  }

  onSaveLeave(leaveData: LeaveRequest): void {
    const editItem = this.selectedEditLeave();
    const cleanStartDate = leaveData.startDate;
    const cleanEndDate = leaveData.endDate < leaveData.startDate ? leaveData.startDate : leaveData.endDate;

    const payload: LeaveRequest = {
      teamMemberId: leaveData.teamMemberId,
      startDate: new Date(cleanStartDate).toISOString(),
      endDate: new Date(cleanEndDate).toISOString(),
      reason: leaveData.reason?.trim() || 'Planned Leave',
      leaveType: leaveData.leaveType || 'Privilege Leave',
      leaveSlot: leaveData.leaveSlot || 'FullDay',
      location: 'Bangalore Offshore',
      createdBy: this.state.currentRole()
    };

    if (editItem) {
      this.saves.closeWhenSaved(LeaveActions.updateLeaveSuccess, () => this.state.updateLeave(editItem.id, payload), () => this.closeLeaveModal());
    } else {
      this.saves.closeWhenSaved(LeaveActions.submitLeaveSuccess, () => this.state.submitLeave(payload), () => this.closeLeaveModal());
    }
  }

  closeLeaveModal(): void {
    this.showLeaveModal.set(false);
    this.selectedEditLeave.set(null);
  }

  onDeleteLeave(id: string): void {
    if (!this.state.canEditOrDelete()) return;
    const leave = this.state.leaves().find(targetLeave => targetLeave.id === id);
    if (leave) {
      this.showLeaveModal.set(false);
      this.selectedEditLeave.set(null);
      this.leaveToDelete.set(leave);
    } else {
      this.state.deleteLeave(id);
      this.showLeaveModal.set(false);
      this.selectedEditLeave.set(null);
    }
  }

  onConfirmDeleteLeave(): void {
    const target = this.leaveToDelete();
    if (target) {
      this.state.deleteLeave(target.id);
      this.leaveToDelete.set(null);
    }
  }

  onCancelDeleteLeave(): void {
    this.leaveToDelete.set(null);
  }
}
