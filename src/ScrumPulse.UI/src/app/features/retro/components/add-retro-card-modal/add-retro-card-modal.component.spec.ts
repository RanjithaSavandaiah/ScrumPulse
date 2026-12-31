import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideStore } from '@ngrx/store';
import { AddRetroCardModalComponent } from './add-retro-card-modal.component';

describe('AddRetroCardModalComponent', () => {
  let component: AddRetroCardModalComponent;
  let fixture: ComponentFixture<AddRetroCardModalComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [AddRetroCardModalComponent],
      providers: [provideStore()]
    }).compileComponents();

    fixture = TestBed.createComponent(AddRetroCardModalComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('should create and offer the three columns for notes', () => {
    expect(component).toBeTruthy();
    expect(component.categories.length).toBe(3);
  });

  it('should apply preset content', () => {
    component.fields.content().value.set(component.presets[0]);
    expect(component.card().content).toBe(component.presets[0]);
  });

  it('should emit save when submitted with valid content', () => {
    spyOn(component.save, 'emit');

    component.fields.content().value.set('Improved CI workflow');
    component.fields.category().value.set('WentWell');
    component.fields.isAnonymous().value.set(false);

    component.onSubmit();
    expect(component.save.emit).toHaveBeenCalledWith(component.card());
    expect(component.validationError()).toBeNull();
  });

  it('should validate mandatory note content on submit', () => {
    spyOn(component.save, 'emit');

    component.fields.content().value.set('   ');
    component.onSubmit();

    expect(component.validationError()).toBe('Retrospective note content is mandatory');
    expect(component.save.emit).not.toHaveBeenCalled();
  });
});
