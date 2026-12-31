import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideStore } from '@ngrx/store';
import { ResolveBlockerModalComponent } from './resolve-blocker-modal.component';
import { Blocker } from '../../../../core/models/scrum.models';

describe('ResolveBlockerModalComponent', () => {
  let component: ResolveBlockerModalComponent;
  let fixture: ComponentFixture<ResolveBlockerModalComponent>;

  const mockBlocker: Blocker = {
    id: 'b-1',
    title: 'Postgres staging connection failed',
    description: '',
    category: 'EnvironmentAccess',
    slaHoursLimit: 8,
    raisedById: 'm-1',
    raisedAtUtc: new Date().toISOString(),
    isResolved: false,
    hoursWaiting: 2,
    isSlaBreached: false
  };

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [ResolveBlockerModalComponent],
      providers: [provideStore()]
    }).compileComponents();

    fixture = TestBed.createComponent(ResolveBlockerModalComponent);
    component = fixture.componentInstance;
    fixture.componentRef.setInput('blocker', mockBlocker);
    fixture.detectChanges();
  });

  it('should create and set preset notes', () => {
    expect(component).toBeTruthy();
    expect(component.presets.length).toBeGreaterThan(0);

    component.setPreset(component.presets[0]);
    expect(component.resolution().notes).toBe(component.presets[0]);
  });

  it('should emit resolve event on confirmation with valid notes and blockedHours', () => {
    spyOn(component.resolve, 'emit');

    component.fields.notes().value.set('Fixed credentials');
    component.fields.blockedHours().value.set(4.5);
    component.onConfirm();

    expect(component.resolve.emit).toHaveBeenCalledWith({
      id: 'b-1',
      notes: 'Fixed credentials',
      blockedHours: 4.5
    });
    expect(component.validationError()).toBeNull();
  });

  it('should validate mandatory resolution notes', () => {
    spyOn(component.resolve, 'emit');

    component.fields.notes().value.set('   ');
    component.onConfirm();

    expect(component.validationError()).toBe('Resolution notes are mandatory');
    expect(component.resolve.emit).not.toHaveBeenCalled();
  });
});
