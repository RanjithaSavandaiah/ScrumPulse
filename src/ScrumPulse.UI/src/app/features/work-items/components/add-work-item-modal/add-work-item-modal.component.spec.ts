import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { Store, provideStore } from '@ngrx/store';
import { AddWorkItemModalComponent } from './add-work-item-modal.component';
import { ScrumStateService } from '../../../../core/services/scrum-state.service';
import { WorkItemActions, appReducers } from '../../../../core/state';

describe('AddWorkItemModalComponent', () => {
  let component: AddWorkItemModalComponent;
  let fixture: ComponentFixture<AddWorkItemModalComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [AddWorkItemModalComponent],
      providers: [
        ScrumStateService,
        provideHttpClient(),
        provideHttpClientTesting(),
        provideStore(appReducers)
      ]
    }).compileComponents();

    fixture = TestBed.createComponent(AddWorkItemModalComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('should create and have types, priorities, and fibonacci story points', () => {
    expect(component).toBeTruthy();
    expect(component.itemTypes.length).toBe(3);
    expect(component.priorities.length).toBe(4);
    expect(component.pointOptions).toContain(3);
    expect(component.pointOptions).toContain(5);
    expect(component.pointOptions).toContain(8);
  });

  it('should offer other stories and bugs as the parent', async () => {
    const item = (id: string, type: string) => ({ id, key: id, title: 'Title', type });
    TestBed.inject(Store).dispatch(WorkItemActions.loadWorkItemsSuccess({ items: [item('SP-1', 'UserStory'), item('SP-2', 'Bug'), item('SP-3', 'TaskPbi')] as never }));

    const edit = TestBed.createComponent(AddWorkItemModalComponent);
    edit.componentRef.setInput('editItem', { ...item('SP-1', 'UserStory'), parentKey: 'SP-2' });
    edit.detectChanges();
    await new Promise(resolve => setTimeout(resolve, 50));

    const select = edit.nativeElement.querySelector('#workItemParentSelect') as HTMLSelectElement;
    expect([...select.options].map(option => option.value)).toEqual(['', 'SP-2']);
    expect(select.value).toBe('SP-2');
  });

  it('should select story points and suggest benchmark hours', () => {
    component.fields.estimatedHours().value.set(null);
    component.selectStoryPoints(5);
    expect(component.item().storyPoints).toBe(5);
    expect<number | null>(component.item().estimatedHours).toBe(20);
  });

  it('should apply estimation from matrix modal', () => {
    component.showMatrixModal = true;
    component.onApplyMatrixEstimation({ points: 8, hours: 32 });
    expect(component.item().storyPoints).toBe(8);
    expect<number | null>(component.item().estimatedHours).toBe(32);
    expect(component.showMatrixModal).toBeFalse();
  });

  it('should emit save when save event is fired', () => {
    const saveSpy = spyOn(component.save, 'emit');

    component.fields.title().value.set('Add user authorization gate');
    component.fields.description().value.set('OAuth 2.1');
    component.fields.acceptanceCriteria().value.set('User can log in with valid OAuth token');
    component.fields.storyPoints().value.set(5);

    component.onSubmit();
    expect(saveSpy).toHaveBeenCalledWith(jasmine.objectContaining({
      title: 'Add user authorization gate',
      storyPoints: 5,
      acceptanceCriteria: 'User can log in with valid OAuth token'
    }));
  });

  it('should block submit and show validation error if User Story is missing acceptance criteria', () => {
    const saveSpy = spyOn(component.save, 'emit');

    component.fields.type().value.set('UserStory');
    component.fields.title().value.set('Story without AC');
    component.fields.acceptanceCriteria().value.set('');

    component.onSubmit();

    expect(saveSpy).not.toHaveBeenCalled();
    expect(component.validationError()).toBe('Acceptance criteria is mandatory to add user story');
    expect(component.isSubmitting()).toBeFalse();
  });

  it('should allow submit if Bug or TechTask does not have acceptance criteria', () => {
    const saveSpy = spyOn(component.save, 'emit');

    component.fields.type().value.set('Bug');
    component.fields.title().value.set('Bug fix without AC');
    component.fields.acceptanceCriteria().value.set('');
    component.fields.storyPoints().value.set(3);

    component.onSubmit();

    expect(saveSpy).toHaveBeenCalled();
    expect(component.validationError()).toBeNull();
  });

  it('should manage delete confirmation modal flow before emitting delete', () => {
    spyOn(component.delete, 'emit');
    fixture.componentRef.setInput('editItem', { id: 'item-999', title: 'Task to delete' });

    expect(component.showDeleteConfirm()).toBeFalse();

    component.onDeletePrompt();
    expect(component.showDeleteConfirm()).toBeTrue();
    expect(component.delete.emit).not.toHaveBeenCalled();

    component.onCancelDelete();
    expect(component.showDeleteConfirm()).toBeFalse();
    expect(component.delete.emit).not.toHaveBeenCalled();

    component.onDeletePrompt();
    component.onConfirmDelete();
    expect(component.showDeleteConfirm()).toBeFalse();
    expect(component.delete.emit).toHaveBeenCalledWith('item-999');
  });
});
