import { SquadHarness } from '../../testing/squad-harness.spec';
import { ANNA, BOB, EVE, OLD_SPRINT, SPRINT, ids } from '../../testing/squad-data.spec';
import { SprintBurndownChartComponent } from './components/sprint-burndown-chart/sprint-burndown-chart.component';
import { WorkItemCardComponent } from './components/work-item-card/work-item-card.component';
import { WorkItemsComponent } from './work-items.component';

let squad: SquadHarness;

describe('WorkItemsComponent', () => {
  beforeEach(() => (squad = new SquadHarness()));
  afterEach(() => localStorage.clear());

  const items = [
    { id: 'w1', title: 'A', assigneeId: 'm1', assigneeName: 'Anna', sprintId: 's1', storyPoints: 4, status: 'Done' },
    { id: 'w2', title: 'B', sprintId: 's1', status: 'Backlog' },
    { id: 'w3', title: 'C', teamId: 'a ', assigneeId: 'gone', sprintId: 's2', storyPoints: 3, status: 'InProgress' },
    { id: 'w4', title: 'D', assigneeId: 'm9', storyPoints: 9, status: 'Done' }
  ];

  it('filters by squad, sprint and assignee, and counts the same way', () => {
    squad.load({ sprints: [SPRINT, OLD_SPRINT], members: [ANNA, BOB, EVE], workItems: items });
    const { component } = squad.render(WorkItemsComponent);
    expect(ids(component.filteredWorkItems()).length).toBe(4);
    expect(component.getItemCount('ALL')).toBe(4);

    squad.inSquad('A');
    expect(ids(component.filteredWorkItems())).toEqual(['w1', 'w2', 'w3']);
    expect(['ALL', 'UNASSIGNED', 'm1'].map(id => component.getItemCount(id))).toEqual([3, 1, 1]);

    component.selectedSprintId.set('s1');
    expect(ids(component.filteredWorkItems())).toEqual(['w1', 'w2']);
    expect(component.getItemCount('ALL')).toBe(2);
    component.selectedAssigneeId.set('UNASSIGNED');
    expect(ids(component.filteredWorkItems())).toEqual(['w2']);
    component.selectedAssigneeId.set('anna');
    expect(ids(component.filteredWorkItems())).toEqual(['w1']);
    expect([component.getSprintItemCount('ALL'), component.getSprintItemCount('s2')]).toEqual([4, 1]);
  });

  it('draws fifty items at a time and starts again when the filter changes', () => {
    const many = Array.from({ length: 120 }, (_, index) => ({ id: `n${index}`, title: `Item ${index}`, sprintId: 's1', status: 'Backlog' }));
    squad.load({ sprints: [SPRINT], workItems: many });
    const { component } = squad.render(WorkItemsComponent);
    expect([component.shownWorkItems().length, component.hiddenItemCount()]).toEqual([50, 70]);

    component.showMoreItems();
    component.showMoreItems();
    expect([component.shownWorkItems().length, component.hiddenItemCount()]).toEqual([120, 0]);

    component.selectedSprintId.set('s1');
    expect([component.shownWorkItems().length, component.hiddenItemCount()]).toEqual([50, 70]);
  });

  it('works out capacity for the chosen sprint', () => {
    const { component } = squad.render(WorkItemsComponent);
    expect(component.sprintCapacitySummary()).toEqual(jasmine.objectContaining({ mCount: 0, committed: 0, velocityRatio: 0 }));
    expect(component.currentEffectiveSprint()).toBeNull();

    squad.load({
      sprints: [SPRINT, OLD_SPRINT],
      members: [BOB],
      workItems: items,
      blockers: [{ id: 'b1', sprintId: 's1', blockedHours: 2 }, { id: 'b2', sprintId: 's1' }],
      leaves: [
        { teamMemberId: 'm2', isApproved: true, startDate: '2026-03-02', endDate: '2026-03-02', leaveSlot: 'FirstHalf' },
        { teamMemberId: 'm2', isApproved: true, startDate: '2026-03-03', endDate: '2026-03-03' },
        { teamMemberId: 'm2', isApproved: true, startDate: '2026-03-04', endDate: '2026-03-05', totalDays: 2 },
        { teamMemberId: 'm2', isApproved: true, startDate: '2026-06-01', endDate: '2026-06-01' }
      ]
    });

    expect(component.sprintCapacitySummary()).toEqual({ workingDays: 10, mCount: 1, grossHours: 80, totalLeaveDays: 3.5, leaveHours: 28, blockerHours: 2, netHours: 50, committed: 10, delivered: 4, velocityRatio: 40 });
    squad.load({ holidays: [{ id: 'h1', date: '2026-03-05', location: '' }] });
    expect(component.sprintCapacitySummary()).withContext('a holiday during leave costs nothing twice').toEqual(jasmine.objectContaining({ workingDays: 9, grossHours: 72, totalLeaveDays: 2.5, netHours: 50 }));
    component.selectedSprintId.set('s2');
    expect(component.sprintCapacitySummary()).toEqual(jasmine.objectContaining({ committed: 3, grossHours: 85, blockerHours: 0 }));
    component.selectedSprintId.set('missing');
    expect(component.currentEffectiveSprint()?.id).toBe('s1');

    squad.load({ sprints: [], members: [{ id: 'm3' }] });
    expect(component.sprintCapacitySummary()).toEqual(jasmine.objectContaining({ mCount: 0, committed: 16, delivered: 13, blockerHours: 2 }));
    squad.load({ sprints: [{ id: 's3', isActive: true }], workItems: [{ id: 'w9', sprintId: 's3', status: 'Done' }] });
    expect(component.sprintCapacitySummary()).toEqual(jasmine.objectContaining({ committed: 0, delivered: 0, totalLeaveDays: 0 }));
  });

  it('creates and updates items with the right sprint and description', () => {
    squad.load({ sprints: [SPRINT] });
    const { component } = squad.render(WorkItemsComponent);
    const create = spyOn(squad.state, 'createWorkItem');
    const update = spyOn(squad.state, 'updateWorkItem');
    const item = { title: ' Login ', description: 'Text', type: 'UserStory', priority: 'Medium', storyPoints: 3, estimatedHours: null, assigneeId: '', sprintId: '', parentKey: '', acceptanceCriteria: '' } as const;

    component.onSaveItem({ ...item, acceptanceCriteria: ' ' });
    expect(squad.error).toHaveBeenCalled();
    expect(create).not.toHaveBeenCalled();

    component.onOpenCreateModal();
    component.onSaveItem({ ...item, acceptanceCriteria: 'Works', estimatedHours: 4, parentKey: 'SP-9' });
    expect(create).toHaveBeenCalledWith({ title: 'Login', description: 'Text\n\n**Acceptance Criteria (DoR):**\nWorks', type: 'UserStory', priority: 'Medium', storyPoints: 3, estimatedHours: 4, sprintId: 's1', assigneeId: null, parentKey: 'SP-9' });

    component.selectedSprintId.set('s7');
    component.selectedItemForEdit.set({ id: 'w1' } as never);
    component.onSaveItem({ ...item, type: 'Bug', storyPoints: undefined as never, estimatedHours: null, assigneeId: 'm1' });
    expect(update).toHaveBeenCalledWith('w1', { title: 'Login', description: 'Text', type: 'Bug', priority: 'Medium', storyPoints: 0, estimatedHours: null, sprintId: 's7', assigneeId: 'm1', parentKey: null });
    expect(component.showNewItemModal()).toBeFalse();

    squad.load({ sprints: [] });
    component.selectedSprintId.set('ALL');
    component.onSaveItem({ ...item, type: 'Bug', storyPoints: undefined as never });
    expect(create.calls.mostRecent().args[0]).toEqual(jasmine.objectContaining({ storyPoints: 0, sprintId: null }));
    component.selectedItemForEdit.set({ id: 'w1' } as never);
    component.onSaveItem({ ...item, type: 'Bug' });
    expect(update.calls.mostRecent().args[1]).toEqual(jasmine.objectContaining({ sprintId: null, assigneeId: null }));
  });

  it('asks for the pull request before an item moves to PR Created', () => {
    squad.load({ workItems: [{ id: 'w1', key: 'SP-1', title: 'Login', status: 'InProgress' }] });
    const { component, fixture } = squad.render(WorkItemsComponent);
    const advance = spyOn(squad.state, 'advanceStage');
    const dialog = () => fixture.nativeElement.querySelector('app-link-pull-request-modal');
    const item = squad.state.workItems()[0];

    component.onAdvanceStage({ item, targetStatus: 'PrCreated' });
    fixture.detectChanges();
    expect(dialog()).not.toBeNull();
    expect(advance).not.toHaveBeenCalled();

    component.onLinkPullRequest(item, { prNumber: '#7', prUrl: 'https://example.com/pull/7' });
    fixture.detectChanges();
    expect(dialog()).toBeNull();
    expect(advance).toHaveBeenCalledOnceWith('w1', 'PrCreated', { prNumber: '#7', prUrl: 'https://example.com/pull/7' });

    component.onAdvanceStage({ item: { ...item, prNumber: '#7', prUrl: 'https://example.com/pull/7' }, targetStatus: 'PrCreated' });
    expect(advance.calls.mostRecent().args).toEqual(['w1', 'PrCreated']);
  });

  it('lets developers edit stories only', () => {
    const { component } = squad.render(WorkItemsComponent);
    const opens = (item: object) => {
      component.onCloseItemModal();
      component.onEditItem(item as never);
      return component.showNewItemModal();
    };

    expect([opens({ type: 'UserStory' }), opens({ type: 'Bug' })]).toEqual([true, false]);
    squad.asScrumMaster();
    expect(opens({ type: 'Bug' })).toBeTrue();
  });

  it('saves and deletes sprints, items and gates', () => {
    squad.load({ sprints: [SPRINT] });
    const { component } = squad.render(WorkItemsComponent);
    const spies = (['createSprint', 'updateSprint', 'deleteSprint', 'deleteWorkItem', 'advanceStage', 'updateQualityGates'] as const).map(name => spyOn(squad.state, name));

    component.openCreateSprintModal();
    expect(component.selectedSprintForEdit()).toBeNull();
    component.onSaveSprint({ name: 'New' });
    component.openEditSprintGoal();
    expect(component.selectedSprintForEdit()?.id).toBe('s1');
    component.openEditSprintGoal(OLD_SPRINT as never);
    expect(component.selectedSprintForEdit()?.id).toBe('s2');
    component.onSaveSprint({ id: 's1' });
    component.selectedSprintId.set('s1');
    component.onDeleteSprint('s2');
    expect(component.selectedSprintId()).toBe('s1');
    component.onDeleteSprint('s1');
    expect(component.selectedSprintId()).toBe('ALL');
    component.onDeleteItem('w1');
    component.onAdvanceStage({ item: { id: 'w1' } as never, targetStatus: 'Done' });
    component.onSaveQualityGates({ id: 'w1', title: 'x' } as never);

    expect(spies.map(spy => spy.calls.count())).toEqual([1, 1, 2, 1, 1, 1]);
    expect(component.showEditSprintModal()).toBeFalse();
  });
});

describe('SprintBurndownChartComponent', () => {
  beforeEach(() => (squad = new SquadHarness()));
  afterEach(() => localStorage.clear());

  const chart = (sprint: object | null, inputs: object = {}) => squad.render(SprintBurndownChartComponent, { sprint, ...inputs }).component;
  const today = new Date();
  const day = (offset: number) => new Date(today.getFullYear(), today.getMonth(), today.getDate() + offset).toISOString();

  it('describes the pace', () => {
    const pace = (points: number, committed: number, start: number, end: number) =>
      chart({ id: 's1', isActive: true, startDate: day(start), endDate: day(end), committedStoryPoints: committed }, { workItems: [{ id: 'w1', sprintId: 's1', status: 'Done', storyPoints: points }] }).burndownData().paceStatus;

    expect(pace(40, 40, -14, 14)).toBe('Completed');
    expect(pace(38, 40, -7, 21)).toBe('Ahead');
    expect(pace(0, 40, -21, 1)).toBe('Behind');
    expect(pace(0, 40, 1, 21)).toBe('OnTrack');
  });

  it('subtracts leave and blocked time and lists who is away', () => {
    const component = chart(SPRINT, {
      members: [ANNA, { ...BOB, isActive: false }],
      leaves: [
        { teamMemberId: 'm1', isApproved: true, startDate: '2026-03-02', endDate: '2026-03-02', leaveSlot: 'FirstHalf', leaveType: 'Sick Leave', teamMemberName: 'Anna (Dev)' },
        { teamMemberId: 'm1', isApproved: true, startDate: '2026-03-03', endDate: '2026-03-03', leaveSlot: 'SecondHalf' },
        { teamMemberId: 'm1', isApproved: true, startDate: '2026-03-04', endDate: '2026-03-04' },
        { teamMemberId: 'm1', isApproved: false, startDate: '2026-03-05', endDate: '2026-03-05' }
      ],
      blockers: [{ sprintId: 's1', blockedHours: 4 }, { blockedHours: 2 }, { sprintId: 's2', blockedHours: 9 }, { sprintId: 's1' }],
      workItems: [{ id: 'w1', sprintId: 's1', status: 'Done', storyPoints: 4, completedAtUtc: '2026-03-03T10:00:00' }, { id: 'w2', status: 'Backlog' }]
    });

    expect(component.capacityAnalysis()).toEqual(jasmine.objectContaining({ memberCount: 1, grossHours: 80, totalLeaveDays: 2, leaveHoursDeducted: 16, blockerHoursDeducted: 6, blockerCount: 3, netAvailableHours: 58, remainingPoints: 6 }));
    expect(component.capacityAnalysis().leaveBreakdown.map(leave => [leave.memberName, leave.slot, leave.leaveType])).toEqual([['Anna', '1st Half', 'Sick Leave'], ['Anna', '2nd Half', 'Planned Leave'], ['Anna', 'Full Day', 'Planned Leave']]);
  });

  it('uses safe defaults for missing data', () => {
    const component = chart({ id: 's1', isActive: false });
    expect(component.capacityAnalysis()).toEqual(jasmine.objectContaining({ netAvailableHours: 0, utilizationRate: 0 }));
    expect(component.burndownData().days.length).toBeGreaterThan(5);
  });
});

describe('WorkItemCardComponent', () => {
  beforeEach(() => (squad = new SquadHarness()));
  afterEach(() => localStorage.clear());

  const card = () => squad.render(WorkItemCardComponent, { item: { id: 'w1', title: 'x', status: 'Backlog' } }).component;

  it('shows how long each finished stage took, and which one is active', () => {
    const component = card();
    const steps = (item: object) => [1, 2, 3, 4, 5, 6, 7].map(step => component.getStepLatencyText(item as never, step));
    const done = '2026-01-01';

    expect(steps({ status: 'Backlog' })).toEqual(Array(7).fill('Pending'));
    expect(steps({ status: 'InProgress', pickedUpAtUtc: done })).toEqual(['0h latency', 'Active', 'Pending', 'Pending', 'Pending', 'Pending', 'Pending']);
    expect(steps({ status: 'PrCreated' })[2]).toBe('Active');
    expect(steps({ status: 'PrApproved' })[3]).toBe('Active');
    expect(steps({ status: 'Merged' })[4]).toBe('Active');
    const stamps = { status: 'Done', pickedUpAtUtc: done, prCreatedAtUtc: done, prApprovedAtUtc: done, prMergedAtUtc: done, completedAtUtc: done };
    expect(steps(stamps)).toEqual(['0h latency', '0h dev', '0h review', '0h merge', '0h testing', '0h total', 'Pending']);
    expect(steps({ ...stamps, pickupLatencyHours: 1, devCycleTimeHours: 2, prReviewLatencyHours: 3, prMergeLatencyHours: 4, qaTestingLatencyHours: 5, totalCycleTimeHours: 6 }).slice(0, 6)).toEqual(['1h latency', '2h dev', '3h review', '4h merge', '5h testing', '6h total']);
  });

  it('names the assignee', () => {
    const component = card();
    squad.load({ members: [ANNA] });
    const name = (item: object) => component.getAssigneeName(item as never);

    expect([name({}), name({ assigneeName: 'Typed' }), name({ assigneeId: 'm1' }), name({ assigneeId: 'x', assigneeName: 'Old' }), name({ assigneeId: 'x' })]).toEqual(['Unassigned', 'Typed', 'Anna (Dev)', 'Old', 'Unassigned']);
  });
});
