import { SquadHarness } from '../../testing/squad-harness.spec';
import { ANNA, EVE, ids } from '../../testing/squad-data.spec';
import { CapacityComponent } from './capacity.component';

let squad: SquadHarness;

describe('CapacityComponent', () => {
  beforeEach(() => (squad = new SquadHarness()));
  afterEach(() => localStorage.clear());

  it('shows the capacity of the active sprint, and refreshes it when leave changes', () => {
    const load = spyOn(squad.state, 'loadSprintCapacity');
    squad.load({ members: [ANNA], sprints: [{ id: 's1', name: 'One', isActive: true }] });
    const { fixture } = squad.render(CapacityComponent);
    expect(load.calls.allArgs()).toEqual([['s1']]);
    squad.load({ leaves: [{ id: 'l1', teamMemberId: 'm1' }] });
    fixture.detectChanges();
    expect(load).toHaveBeenCalledTimes(2);
    squad.load({ sprints: [] });
    fixture.detectChanges();
    expect(load.calls.mostRecent().args).toEqual([undefined]);
  });

  it('filters leave by squad, person and period', () => {
    const year = new Date().getFullYear();
    squad.load({
      members: [ANNA, EVE],
      leaves: [
        { id: 'l1', teamMemberId: 'm1', startDate: `${year}-03-02`, endDate: `${year}-03-02`, totalDays: 1 },
        { id: 'l2', teamMemberName: 'anna (dev)', startDate: `${year - 1}-03-02`, endDate: `${year - 1}-03-02`, totalDays: 1 },
        { id: 'l3', teamMemberId: 'm9', startDate: `${year}-03-02`, endDate: `${year}-03-02`, totalDays: 1 }
      ]
    });
    const { component } = squad.render(CapacityComponent);
    expect(ids(component.filteredLeaves())).toEqual(['l1', 'l2', 'l3']);
    squad.inSquad('A');
    expect(ids(component.filteredLeaves())).toEqual(['l1', 'l2']);
    component.onPeriodChange(`YEAR_${year}`);
    expect(ids(component.filteredLeaves())).toEqual(['l1']);
    component.onPeriodChange('ALL');
    component.selectedMemberId.set('m1');
    expect(ids(component.filteredLeaves())).toEqual(['l1']);

    component.onPeriodChange('CUSTOM');
    expect(component.customStartDate()).toMatch(/-01$/);
    const start = component.customStartDate();
    component.onPeriodChange('CUSTOM');
    expect(component.customStartDate()).toBe(start);
    component.clearCustomDates();
    expect(ids(component.filteredLeaves())).toEqual(['l1']);
    expect(component.sprintDailyHours).toBe(8.5);
  });

  it('books, changes and cancels leave', () => {
    squad.load({ members: [ANNA], leaves: [{ id: 'l1', teamMemberId: 'm1', startDate: '2026-03-02', endDate: '2026-03-02', totalDays: 1 }] });
    const { component } = squad.render(CapacityComponent);
    const submit = spyOn(squad.state, 'submitLeave');
    const update = spyOn(squad.state, 'updateLeave');
    const remove = spyOn(squad.state, 'deleteLeave');
    const leave = { id: 'l1' } as never;

    component.openCreateLeave();
    component.onSaveLeave({ teamMemberId: 'm1', startDate: '2026-03-05', endDate: '2026-03-01', reason: ' ', leaveType: '' } as never);
    expect(submit).toHaveBeenCalledOnceWith(jasmine.objectContaining({ startDate: '2026-03-05T00:00:00.000Z', endDate: '2026-03-05T00:00:00.000Z', reason: 'Planned Leave', leaveType: 'Privilege Leave', leaveSlot: 'FullDay' }));
    component.openEditLeave(leave);
    component.onDeleteLeave('l1');
    expect([component.showLeaveModal(), component.leaveToDelete()]).toEqual([false, null]);

    squad.asScrumMaster();
    component.openEditLeave(leave);
    component.onSaveLeave({ teamMemberId: 'gone', startDate: '2026-03-01', endDate: '2026-03-02', reason: 'Trip', leaveType: 'Comp Off', leaveSlot: 'FirstHalf' });
    expect(update).toHaveBeenCalledOnceWith('l1', jasmine.objectContaining({ reason: 'Trip', leaveSlot: 'FirstHalf' }));
    component.onConfirmDeleteLeave();
    component.onDeleteLeave('l1');
    component.onCancelDeleteLeave();
    component.onDeleteLeave('l1');
    component.onConfirmDeleteLeave();
    component.onDeleteLeave('unsaved');
    expect(remove.calls.allArgs()).toEqual([['l1'], ['unsaved']]);
  });
});
