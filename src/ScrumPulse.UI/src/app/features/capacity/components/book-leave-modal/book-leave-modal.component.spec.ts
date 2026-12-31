import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { provideStore } from '@ngrx/store';
import { BookLeaveModalComponent } from './book-leave-modal.component';
import { ScrumStateService } from '../../../../core/services/scrum-state.service';
import { appReducers } from '../../../../core/state';

describe('BookLeaveModalComponent', () => {
  let component: BookLeaveModalComponent;
  let fixture: ComponentFixture<BookLeaveModalComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [BookLeaveModalComponent],
      providers: [
        ScrumStateService,
        provideHttpClient(),
        provideHttpClientTesting(),
        provideStore(appReducers)
      ]
    }).compileComponents();

    fixture = TestBed.createComponent(BookLeaveModalComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('should create and calculate duration days for full day and half days', () => {
    expect(component).toBeTruthy();
    expect(component.isEditMode).toBeFalse();

    component.onSelectSlot('FirstHalf');
    expect(component.selectedDurationDays).toBe(0.5);

    component.fields.leaveSlot().value.set('FullDay');
    component.fields.startDate().value.set('2026-09-01');
    component.fields.endDate().value.set('2026-09-03');
    expect(component.selectedDurationDays).toBeGreaterThanOrEqual(1);
  });

  it('should detect invalid date ranges', () => {
    component.fields.startDate().value.set('2026-09-10');
    component.fields.endDate().value.set('2026-09-05');
    expect(component.isInvalidDateRange).toBeTrue();

    component.fields.endDate().value.set('2026-09-12');
    expect(component.isInvalidDateRange).toBeFalse();
  });

  it('should emit save event on valid submission via onConfirmSubmit', () => {
    spyOn(component.save, 'emit');

    component.fields.teamMemberId().value.set('m-1');
    component.fields.startDate().value.set('2026-09-10');
    component.fields.endDate().value.set('2026-09-11');
    component.fields.reason().value.set('Conference');

    expect(component.canSubmit).toBeTrue();
    component.onConfirmSubmit();
    expect(component.save.emit).toHaveBeenCalledWith(jasmine.objectContaining({
      teamMemberId: 'm-1',
      reason: 'Conference'
    }));
  });

  it('should emit delete event when editLeave exists', () => {
    spyOn(component.delete, 'emit');

    fixture.componentRef.setInput('editLeave', {
      id: 'leave-99',
      teamMemberId: 'm-1',
      teamMemberName: 'John',
      startDate: '2026-09-10',
      endDate: '2026-09-11',
      leaveSlot: 'FullDay',
      reason: 'Sick',
      leaveType: 'Sick Leave',
      location: 'Bangalore',
      isApproved: true,
      totalDays: 2
    });

    component.onDelete();
    expect(component.delete.emit).toHaveBeenCalledWith('leave-99');
  });

  it('should validate mandatory fields on confirm submit', () => {
    spyOn(component.save, 'emit');

    component.fields.teamMemberId().value.set('');
    component.onConfirmSubmit();
    expect(component.validationError()).toBe('Please select a team member');
    expect(component.save.emit).not.toHaveBeenCalled();

    component.fields.teamMemberId().value.set('m-1');
    component.fields.reason().value.set('   ');
    component.onConfirmSubmit();
    expect(component.validationError()).toBe('Reason is mandatory');
    expect(component.save.emit).not.toHaveBeenCalled();

    component.fields.reason().value.set('Vacation');
    component.fields.startDate().value.set('2026-09-20');
    component.fields.endDate().value.set('2026-09-10');
    component.onConfirmSubmit();
    expect(component.validationError()).toBe('End date cannot be earlier than start date');
    expect(component.save.emit).not.toHaveBeenCalled();
  });
});
