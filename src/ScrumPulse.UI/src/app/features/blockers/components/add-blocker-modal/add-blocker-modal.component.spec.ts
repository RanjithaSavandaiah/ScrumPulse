import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideStore } from '@ngrx/store';
import { AddBlockerModalComponent } from './add-blocker-modal.component';

describe('AddBlockerModalComponent', () => {
  let component: AddBlockerModalComponent;
  let fixture: ComponentFixture<AddBlockerModalComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [AddBlockerModalComponent],
      providers: [provideStore()]
    }).compileComponents();

    fixture = TestBed.createComponent(AddBlockerModalComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('should create and initialize default form', () => {
    expect(component).toBeTruthy();
    expect(component.blocker().slaHoursLimit).toBe(4);
    expect(component.categories.length).toBe(4);
  });

  it('should apply preset title cleanly', () => {
    component.fields.title().value.set(component.presets[0]);
    expect(component.blocker().title).toBe(component.presets[0]);
  });

  it('should emit save when form is submitted with title and blockedHours', () => {
    spyOn(component.save, 'emit');

    component.fields.title().value.set('DB down');
    component.fields.description().value.set('Timeout');
    component.fields.category().value.set('EnvironmentAccess');
    component.fields.slaHoursLimit().value.set(8);
    component.fields.blockedHours().value.set(12.5);

    component.save.emit(component.blocker());
    expect(component.save.emit).toHaveBeenCalledWith(jasmine.objectContaining({
      title: 'DB down',
      blockedHours: 12.5
    }));
  });

  it('should validate mandatory title and description on onSubmit', () => {
    spyOn(component.save, 'emit');

    component.fields.title().value.set('');
    component.fields.description().value.set('Timeout');
    component.onSubmit();
    expect(component.validationError()).toBe('Blocker title is mandatory');
    expect(component.save.emit).not.toHaveBeenCalled();

    component.fields.title().value.set('Database unreachable');
    component.fields.description().value.set('  ');
    component.onSubmit();
    expect(component.validationError()).toBe('Blocker context is mandatory');
    expect(component.save.emit).not.toHaveBeenCalled();

    component.fields.description().value.set('Urgent connection needed');
    component.onSubmit();
    expect(component.validationError()).toBeNull();
    expect(component.save.emit).toHaveBeenCalledWith(component.blocker());
  });

  it('should emit close event', () => {
    spyOn(component.close, 'emit');
    component.close.emit();
    expect(component.close.emit).toHaveBeenCalled();
  });
});
