import { Component, OnInit, inject, signal, input, output } from '@angular/core';

import { FormField, form, disabled, required } from '@angular/forms/signals';
import { IconComponent, IconName } from '../../../../core/components/icon/icon.component';
import { firstError, notBefore, text } from '../../../../core/forms/rules';
import { LeaveRequest } from '../../../../core/models/requests';
import { LeaveSlot, TeamLeave, TeamMember } from '../../../../core/models/scrum.models';
import { injectSaving } from '../../../../core/services/dialog-saves.service';
import { ScrumStateService } from '../../../../core/services/scrum-state.service';

import { CORE_PIPES } from '../../../../core/pipes';
import { DEFAULT_DAILY_WORKING_HOURS } from '../../../../core/constants/scrum.constants';

@Component({
  selector: 'app-book-leave-modal',
  imports: [FormField, IconComponent, ...CORE_PIPES],
  templateUrl: './book-leave-modal.component.html',
  styleUrl: './book-leave-modal.component.css'
})
export class BookLeaveModalComponent implements OnInit {
  state = inject(ScrumStateService);

  readonly members = input<TeamMember[]>([]);
  readonly editLeave = input<TeamLeave | null>(null);
  readonly close = output<void>();
  readonly save = output<LeaveRequest>();
  readonly delete = output<string>();

  readonly isSubmitting = injectSaving();
  readonly validationError = signal<string | null>(null);

  readonly leave = signal<LeaveRequest>({
    teamMemberId: '',
    startDate: new Date().toISOString().split('T')[0],
    endDate: new Date().toISOString().split('T')[0],
    leaveSlot: 'FullDay',
    reason: '',
    leaveType: 'Privilege Leave'
  });

  readonly fields = form(this.leave, path => {
    required(path.teamMemberId, { message: 'Please select a team member' });
    required(path.startDate, { message: 'Start date is mandatory' });
    required(path.endDate, { message: 'End date is mandatory' });
    notBefore(path.endDate, path.startDate, 'End date cannot be earlier than start date');
    disabled(path.endDate, ({ valueOf }) => valueOf(path.leaveSlot) !== 'FullDay');
    text(path.reason, 'Reason', { max: 500, mandatory: true });
  });

  get isEditMode(): boolean {
    return !!this.editLeave();
  }

  get isInvalidDateRange(): boolean {
    if (!this.leave().startDate || !this.leave().endDate) return false;
    return this.leave().endDate < this.leave().startDate;
  }

  get selectedDurationDays(): number {
    if (this.leave().leaveSlot !== 'FullDay') return 0.5;
    if (!this.leave().startDate || !this.leave().endDate) return 1;
    const start = new Date(this.leave().startDate);
    const end = new Date(this.leave().endDate);
    if (end < start) return 0;
    return Math.max(1, Math.round((end.getTime() - start.getTime()) / (1000 * 60 * 60 * 24)) + 1);
  }

  Math = Math;
  get sprintDailyHours(): number {
    return this.state.activeSprint()?.dailyWorkingHours || DEFAULT_DAILY_WORKING_HOURS;
  }

  get canSubmit(): boolean {
    return this.fields().valid();
  }

  leaveTypes: { value: string; label: string; icon: IconName; description: string }[] = [
    { value: 'Privilege Leave', label: 'Privilege Leave', icon: 'palmtree', description: 'Vacation and personal days' },
    { value: 'Sick Leave', label: 'Sick Leave', icon: 'shield-alert', description: 'Illness or a medical appointment' },
    { value: 'Comp Off', label: 'Comp Off', icon: 'gift', description: 'For weekend work' },
    { value: 'Offshore Public Holiday', label: 'Offshore Public Holiday', icon: 'calendar', description: 'Holiday at the offshore location' }
  ];

  slotOptions: { value: LeaveSlot; label: string; description: string; duration: string }[] = [
    { value: 'FullDay', label: 'Full Day', description: 'Standard full day off', duration: '1.0 Day' },
    { value: 'FirstHalf', label: 'First Half (Morning)', description: 'Morning off • Available 2nd half', duration: '0.5 Day' },
    { value: 'SecondHalf', label: 'Second Half (Afternoon)', description: 'Available 1st half • Afternoon off', duration: '0.5 Day' }
  ];

  reasonPresets = [
    'Annual Family Vacation',
    'Personal Errands / Doctor Appointment',
    'Festival Public Holiday (Diwali / New Year)',
    'Sprint Crunch / Weekend Support Comp Off',
    'Medical Checkup / Sick Leave'
  ];

  get teamMembers(): TeamMember[] {
    return this.members().length > 0 ? this.members() : this.state.squadMembers();
  }

  ngOnInit(): void {
    const editLeave = this.editLeave();
    if (editLeave) {
      const sDate = editLeave.startDate ? new Date(editLeave.startDate).toISOString().split('T')[0] : new Date().toISOString().split('T')[0];
      const eDate = editLeave.endDate ? new Date(editLeave.endDate).toISOString().split('T')[0] : sDate;

      this.leave.set({
        teamMemberId: editLeave.teamMemberId || '',
        startDate: sDate,
        endDate: eDate < sDate ? sDate : eDate,
        leaveSlot: editLeave.leaveSlot || 'FullDay',
        reason: editLeave.reason || '',
        leaveType: editLeave.leaveType || 'Privilege Leave'
      });
    } else if (!this.leave().teamMemberId && this.teamMembers.length > 0) {
      this.fields.teamMemberId().value.set(this.teamMembers[0].id);
    }
  }

  onSelectSlot(slot: LeaveSlot): void {
    this.fields.leaveSlot().value.set(slot);
    if (slot !== 'FullDay') {
      this.fields.endDate().value.set(this.leave().startDate);
    }
  }

  onStartDateChange(): void {
    if (!this.leave().endDate || this.leave().endDate < this.leave().startDate || this.leave().leaveSlot !== 'FullDay') {
      this.fields.endDate().value.set(this.leave().startDate);
    }
  }

  applyHalfDay(slot: Exclude<LeaveSlot, 'FullDay'>): void {
    this.onSelectSlot(slot);
    this.fields.endDate().value.set(this.leave().startDate);
  }

  applyDuration(days: number): void {
    this.fields.leaveSlot().value.set('FullDay');
    const start = new Date(this.leave().startDate || new Date());
    const end = new Date(start);
    end.setDate(start.getDate() + (days - 1));
    this.fields.endDate().value.set(end.toISOString().split('T')[0]);
  }

  setReason(preset: string): void {
    this.fields.reason().value.set(preset);
  }

  onConfirmSubmit(): void {
    if (this.isSubmitting()) return;

    const error = firstError(this.fields);
    this.validationError.set(error);
    if (error) return;

    const leave = this.leave();
    this.save.emit({
      ...leave,
      endDate: leave.leaveSlot === 'FullDay' ? leave.endDate : leave.startDate,
      reason: leave.reason.trim()
    });
  }

  onDelete(): void {
    const editLeave = this.editLeave();
    if (editLeave) {
      this.delete.emit(editLeave.id);
    }
  }
}
