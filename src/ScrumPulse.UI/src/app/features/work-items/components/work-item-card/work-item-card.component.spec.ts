import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { provideStore } from '@ngrx/store';
import { WorkItemCardComponent } from './work-item-card.component';
import { ScrumStateService } from '../../../../core/services/scrum-state.service';
import { appReducers } from '../../../../core/state';
import { WorkItem } from '../../../../core/models/scrum.models';

describe('WorkItemCardComponent', () => {
  let component: WorkItemCardComponent;
  let fixture: ComponentFixture<WorkItemCardComponent>;

  const mockItem: WorkItem = {
    id: 'wi-1',
    key: 'SP-101',
    title: 'Implement Dark Mode',
    description: 'Provide high contrast theme',
    type: 'UserStory',
    status: 'InProgress',
    priority: 'High',
    storyPoints: 5,
    estimatedHours: 20,
    assigneeId: 'm-1',
    assigneeName: 'Alice',
    sprintId: 'sp-1',
    isEscapedDefect: false,
    createdAtUtc: '2026-09-01T00:00:00Z',
    dorAcceptanceCriteriaDefined: true,
    dorDependenciesIdentified: true,
    dorWireframeAvailable: true,
    dodUnitTestsPassed: true,
    dodPeerReviewCompleted: true,
    dodMergedToMaster: false,
    dodStagingVerified: false
  };

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [WorkItemCardComponent],
      providers: [
        ScrumStateService,
        provideHttpClient(),
        provideHttpClientTesting(),
        provideStore(appReducers)
      ]
    }).compileComponents();

    fixture = TestBed.createComponent(WorkItemCardComponent);
    component = fixture.componentInstance;
    fixture.componentRef.setInput('item', { ...mockItem });
    fixture.detectChanges();
  });

  it('should create and render work item details', () => {
    expect(component).toBeTruthy();
    expect(fixture.nativeElement.querySelector('.status-badge').textContent).toContain('In Progress');
  });

  it('should resolve assignee name correctly', () => {
    expect(component.getAssigneeName(component.item())).toBe('Alice');

    const unassignedItem = { ...mockItem, assigneeId: '', assigneeName: '' };
    expect(component.getAssigneeName(unassignedItem)).toBe('Unassigned');
  });

  it('should return correct status, type, and priority colors and labels', () => {
    expect(component.getStatusLabel('Backlog')).toBe('Backlog');
    expect(component.getStatusLabel('InQa')).toBe('In QA Testing');
    expect((['UserStory', 'Bug', 'TaskPbi', 'TechDebtSpike'] as const).map(type => component.getTypeColor(type))).toEqual(['var(--secondary-text)', 'var(--danger-text)', 'var(--purple-text)', 'var(--warning-text)']);
    expect((['Low', 'Medium', 'High', 'Critical'] as const).map(priority => component.getPriorityColor(priority))).toEqual(['var(--text-muted)', 'var(--secondary-text)', 'var(--warning-text)', 'var(--danger-text)']);
  });

  it('should emit events on advanceStage, openGates, and editItem', () => {
    spyOn(component.advanceStage, 'emit');
    spyOn(component.openGates, 'emit');
    spyOn(component.editItem, 'emit');

    const item = component.item();
    component.advanceStage.emit({ item: item, targetStatus: 'Done' });
    expect(component.advanceStage.emit).toHaveBeenCalledWith({ item: item, targetStatus: 'Done' });

    component.openGates.emit(item);
    expect(component.openGates.emit).toHaveBeenCalledWith(item);

    component.editItem.emit(item);
    expect(component.editItem.emit).toHaveBeenCalledWith(item);
  });

  it('should evaluate canEditItem correctly for Scrum Master and Developer roles', () => {
    const canEditSpy = spyOn(component.state, 'canEditOrDelete').and.returnValue(true);
    expect(component.canEditItem(component.item())).toBeTrue();

    const bugItem: WorkItem = { ...mockItem, type: 'Bug' };
    expect(component.canEditItem(bugItem)).toBeTrue();

    canEditSpy.and.returnValue(false);
    spyOn(component.state, 'currentRole').and.returnValue('Developer');

    const storyItem: WorkItem = { ...mockItem, type: 'UserStory' };
    expect(component.canEditItem(storyItem)).toBeTrue();

    expect(component.canEditItem(bugItem)).toBeFalse();

    const taskItem: WorkItem = { ...mockItem, type: 'TaskPbi' };
    expect(component.canEditItem(taskItem)).toBeFalse();
  });

  it('should render date timestamps below status in each stage step', () => {
    fixture.componentRef.setInput('item', {
      ...mockItem,
      pickedUpAtUtc: '2026-09-01T10:30:00Z',
      prCreatedAtUtc: '2026-09-02T14:15:00Z',
      prApprovedAtUtc: '2026-09-03T14:00:00Z',
      prMergedAtUtc: '2026-09-03T16:00:00Z',
      qaStartedAtUtc: '2026-09-04T09:00:00Z',
      completedAtUtc: '2026-09-05T11:20:00Z'
    });
    fixture.detectChanges();

    const compiled = fixture.nativeElement as HTMLElement;
    const pickedUpTimestamp = compiled.querySelector('[data-testid="stage-timestamp-picked-up"]');
    const prCreatedTimestamp = compiled.querySelector('[data-testid="stage-timestamp-pr-created"]');
    const prApprovedTimestamp = compiled.querySelector('[data-testid="stage-timestamp-pr-approved"]');
    const prMergedTimestamp = compiled.querySelector('[data-testid="stage-timestamp-pr-merged"]');
    const qaStartedTimestamp = compiled.querySelector('[data-testid="stage-timestamp-qa-started"]');
    const completedTimestamp = compiled.querySelector('[data-testid="stage-timestamp-completed"]');

    expect(pickedUpTimestamp).toBeTruthy();
    expect(pickedUpTimestamp?.textContent).toContain('Sep 1, 2026');
    expect(prCreatedTimestamp?.textContent).toContain('Sep 2, 2026');
    expect(prApprovedTimestamp?.textContent).toContain('Sep 3, 2026');
    expect(prMergedTimestamp?.textContent).toContain('Sep 3, 2026');
    expect(qaStartedTimestamp?.textContent).toContain('Sep 4, 2026');
    expect(completedTimestamp?.textContent).toContain('Sep 5, 2026');
  });

  it('should render dash for pending stage step timestamps', () => {
    fixture.componentRef.setInput('item', {
      ...mockItem,
      pickedUpAtUtc: undefined,
      prCreatedAtUtc: undefined,
      prApprovedAtUtc: undefined,
      prMergedAtUtc: undefined,
      qaStartedAtUtc: undefined,
      completedAtUtc: undefined
    });
    fixture.detectChanges();

    const compiled = fixture.nativeElement as HTMLElement;
    const pickedUpTimestamp = compiled.querySelector('[data-testid="stage-timestamp-picked-up"]');
    const completedTimestamp = compiled.querySelector('[data-testid="stage-timestamp-completed"]');
    expect(pickedUpTimestamp?.textContent?.trim()).toBe('-');
    expect(completedTimestamp?.textContent?.trim()).toBe('-');
  });

  it('should display actual elapsed working hours and NEVER Active on completed stages when Done', () => {
    const doneItem: WorkItem = {
      ...mockItem,
      status: 'Done',
      pickedUpAtUtc: '2026-08-03T11:00:00Z',
      prCreatedAtUtc: '2026-08-04T12:30:00Z',
      prApprovedAtUtc: '2026-08-04T16:30:00Z',
      prMergedAtUtc: '2026-08-04T17:30:00Z',
      qaStartedAtUtc: '2026-08-04T17:30:00Z',
      completedAtUtc: '2026-08-05T12:00:00Z',
      pickupLatencyHours: 2.0,
      devCycleTimeHours: 10.0,
      prReviewLatencyHours: 4.0,
      prMergeLatencyHours: 1.0,
      qaTestingLatencyHours: 3.0,
      totalCycleTimeHours: 20.0
    };

    fixture.componentRef.setInput('item', doneItem);
    fixture.detectChanges();

    expect(component.getStepLatencyText(doneItem, 1)).toBe('2h latency');
    expect(component.getStepLatencyText(doneItem, 2)).toBe('10h dev');
    expect(component.getStepLatencyText(doneItem, 3)).toBe('4h review');
    expect(component.getStepLatencyText(doneItem, 4)).toBe('1h merge');
    expect(component.getStepLatencyText(doneItem, 5)).toBe('3h testing');
    expect(component.getStepLatencyText(doneItem, 6)).toBe('20h total');

    const compiled = fixture.nativeElement as HTMLElement;
    const stepVals = Array.from(compiled.querySelectorAll('.step-val')).map(element => element.textContent?.trim());
    expect(stepVals.includes('Active')).toBeFalse();
  });

  it('should display 0h dev when latency is 0 and never fall back to Active', () => {
    const itemWithZeroLatency: WorkItem = {
      ...mockItem,
      status: 'InQa',
      pickedUpAtUtc: '2026-08-03T11:00:00Z',
      prCreatedAtUtc: '2026-08-03T11:00:00Z',
      prApprovedAtUtc: '2026-08-03T12:00:00Z',
      prMergedAtUtc: '2026-08-03T13:00:00Z',
      qaStartedAtUtc: '2026-08-03T13:00:00Z',
      pickupLatencyHours: 0,
      devCycleTimeHours: 0,
      prReviewLatencyHours: 1.0,
      prMergeLatencyHours: 1.0,
      qaTestingLatencyHours: undefined
    };

    expect(component.getStepLatencyText(itemWithZeroLatency, 1)).toBe('0h latency');
    expect(component.getStepLatencyText(itemWithZeroLatency, 2)).toBe('0h dev');
    expect(component.getStepLatencyText(itemWithZeroLatency, 3)).toBe('1h review');
    expect(component.getStepLatencyText(itemWithZeroLatency, 4)).toBe('1h merge');
    expect(component.getStepLatencyText(itemWithZeroLatency, 5)).toBe('Active');
    expect(component.getStepLatencyText(itemWithZeroLatency, 6)).toBe('Pending');
  });

  it('should show Active ONLY on the stage currently in progress', () => {
    const inProgressItem: WorkItem = {
      ...mockItem,
      status: 'InProgress',
      pickedUpAtUtc: '2026-08-03T11:00:00Z',
      prCreatedAtUtc: undefined,
      pickupLatencyHours: 1.5
    };

    expect(component.getStepLatencyText(inProgressItem, 1)).toBe('1.5h latency');
    expect(component.getStepLatencyText(inProgressItem, 2)).toBe('Active');
    expect(component.getStepLatencyText(inProgressItem, 3)).toBe('Pending');
    expect(component.getStepLatencyText(inProgressItem, 4)).toBe('Pending');
    expect(component.getStepLatencyText(inProgressItem, 5)).toBe('Pending');
    expect(component.getStepLatencyText(inProgressItem, 6)).toBe('Pending');
  });
});

