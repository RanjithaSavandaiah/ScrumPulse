import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { provideStore } from '@ngrx/store';
import { GiveKudosModalComponent } from './give-kudos-modal.component';
import { ScrumStateService } from '../../../../core/services/scrum-state.service';
import { appReducers } from '../../../../core/state';

describe('GiveKudosModalComponent', () => {
  let component: GiveKudosModalComponent;
  let fixture: ComponentFixture<GiveKudosModalComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [GiveKudosModalComponent],
      providers: [
        ScrumStateService,
        provideHttpClient(),
        provideHttpClientTesting(),
        provideStore(appReducers)
      ]
    }).compileComponents();

    fixture = TestBed.createComponent(GiveKudosModalComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('should create and have 6 badge categories', () => {
    expect(component).toBeTruthy();
    expect(component.badges.length).toBe(6);
  });

  it('should apply preset messages cleanly', () => {
    component.fields.message().value.set(component.presets[0]);
    expect(component.kudos().message).toBe(component.presets[0]);
  });

  it('should emit save when form is submitted with valid fields', () => {
    spyOn(component.save, 'emit');

    component.fields.senderId().value.set('m-1');
    component.fields.receiverId().value.set('m-2');
    component.fields.badge().value.set('TeamPlayer');
    component.fields.message().value.set('Great work on the release');

    component.onSubmit();
    expect(component.save.emit).toHaveBeenCalledWith(component.kudos());
    expect(component.validationError()).toBeNull();
  });

  it('should validate mandatory fields on submit', () => {
    spyOn(component.save, 'emit');

    component.fields.senderId().value.set('');
    component.onSubmit();
    expect(component.validationError()).toBe('Please select who is giving kudos');
    expect(component.save.emit).not.toHaveBeenCalled();

    component.fields.senderId().value.set('m-1');
    component.fields.receiverId().value.set('');
    component.onSubmit();
    expect(component.validationError()).toBe('Please select teammate to appreciate');
    expect(component.save.emit).not.toHaveBeenCalled();

    component.fields.receiverId().value.set('m-2');
    component.fields.message().value.set('   ');
    component.onSubmit();
    expect(component.validationError()).toBe('Appreciation message is mandatory');
    expect(component.save.emit).not.toHaveBeenCalled();
  });
});
