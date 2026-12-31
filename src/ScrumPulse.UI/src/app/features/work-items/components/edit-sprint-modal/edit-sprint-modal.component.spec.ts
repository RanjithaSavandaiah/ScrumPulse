import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { provideStore } from '@ngrx/store';
import { EditSprintModalComponent } from './edit-sprint-modal.component';
import { ScrumStateService } from '../../../../core/services/scrum-state.service';
import { appReducers } from '../../../../core/state';

describe('EditSprintModalComponent', () => {
  let component: EditSprintModalComponent;
  let fixture: ComponentFixture<EditSprintModalComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [EditSprintModalComponent],
      providers: [
        ScrumStateService,
        provideHttpClient(),
        provideHttpClientTesting(),
        provideStore(appReducers)
      ]
    }).compileComponents();

    fixture = TestBed.createComponent(EditSprintModalComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('should create and calculate working days', () => {
    expect(component).toBeTruthy();
    expect(component.calculatedWorkingDays).toBeGreaterThan(0);
    expect(component.plan().dailyWorkingHours).toBe(8.5);
  });

  it('should emit save when submitted with valid name', () => {
    spyOn(component.save, 'emit');

    component.fields.name().value.set('Sprint 34');
    component.fields.goal().value.set('Complete OAuth and Native Federation');
    component.fields.committedStoryPoints().value.set(40);

    component.onSubmit();
    expect(component.save.emit).toHaveBeenCalledWith(jasmine.objectContaining({
      name: 'Sprint 34',
      committedStoryPoints: 40
    }));
  });

  it('should not emit save when name is blank and set validation error', () => {
    spyOn(component.save, 'emit');

    component.fields.name().value.set('   ');
    component.onSubmit();

    expect(component.save.emit).not.toHaveBeenCalled();
    expect(component.validationError()).toBe('Sprint name is mandatory');
  });

  it('should validate start date, end date, and date sequence', () => {
    spyOn(component.save, 'emit');

    component.fields.name().value.set('Sprint 35');
    component.fields.startDate().value.set('');
    component.onSubmit();
    expect(component.validationError()).toBe('Start date is mandatory');
    expect(component.save.emit).not.toHaveBeenCalled();

    component.fields.startDate().value.set('2026-09-10');
    component.fields.endDate().value.set('');
    component.onSubmit();
    expect(component.validationError()).toBe('End date is mandatory');
    expect(component.save.emit).not.toHaveBeenCalled();

    component.fields.endDate().value.set('2026-09-01');
    component.onSubmit();
    expect(component.validationError()).toBe('End date cannot be earlier than start date');
    expect(component.save.emit).not.toHaveBeenCalled();
  });

  it('should enable submission and emit save when only sprint name is provided with optional goal', () => {
    spyOn(component.save, 'emit');

    component.fields.name().value.set('Sprint 99');
    component.fields.goal().value.set(''); // empty optional goal
    expect(component.canSubmit).toBeTrue();

    component.onSubmit();
    expect(component.validationError()).toBeNull();
    expect(component.save.emit).toHaveBeenCalledWith(jasmine.objectContaining({
      name: 'Sprint 99',
      goal: ''
    }));
  });
});
