import { SquadHarness } from '../../testing/squad-harness.spec';
import { ANNA, SPRINT, click, ids } from '../../testing/squad-data.spec';
import { TechHubComponent } from './tech-hub.component';

let squad: SquadHarness;

describe('TechHubComponent', () => {
  beforeEach(() => (squad = new SquadHarness()));
  afterEach(() => localStorage.clear());

  const debt = { id: 't1', title: 'Old lib', status: 'InProgress', severity: 'High' };
  const talk = { id: 'x1', topic: 'Signals', presenterId: 'm1', talkDate: '2026-01-01' };

  it('filters debt and names people and sprints', () => {
    squad.load({ members: [ANNA], sprints: [SPRINT], techDebt: [debt, { id: 't2', title: 'New' }], techTalks: [talk] });
    const { component } = squad.render(TechHubComponent);

    expect(component.filteredTechDebt().length).toBe(2);
    component.techDebtFilter.set('InProgress');
    expect(ids(component.filteredTechDebt())).toEqual(['t1']);
    component.techDebtFilter.set('Identified');
    expect(ids(component.filteredTechDebt())).toEqual(['t2']);
    expect([{ presenterName: 'Eve (QA)' }, talk, {}].map(row => component.getPresenterName(row as never))).toEqual(['Eve', 'Anna', 'Team Member']);
    expect([component.getSprintName(), component.getSprintName('s1'), component.getSprintName('gone')]).toEqual(['Unassigned Backlog', 'One', 'Unassigned Backlog']);
    expect([{ assigneeName: 'Eve (QA)' }, { assigneeId: 'm1' }, { assigneeId: 'gone' }, {}].map(row => component.getAssigneeName(row as never))).toEqual(['Eve', 'Anna', 'Unassigned', 'Unassigned']);
  });

  it('saves, resolves and confirms before deleting', () => {
    squad.load({ techDebt: [debt], techTalks: [talk] });
    const { component } = squad.render(TechHubComponent);
    const calls = (['createTechDebt', 'updateTechDebt', 'deleteTechDebt', 'resolveTechDebt', 'logTechTalk', 'updateTechTalk', 'deleteTechTalk'] as const).map(name => spyOn(squad.state, name));

    component.openCreateTechDebt();
    component.saveTechDebt({ title: 'x' } as never);
    component.openEditTechDebt(debt as never);
    component.saveTechDebt({ id: 't1', title: 'x' } as never);
    component.toggleResolveTechDebt(debt as never, click);
    component.toggleResolveTechDebt({ ...debt, status: 'Resolved' } as never, click);
    expect(calls[3].calls.allArgs()).toEqual([['t1', 'Resolved'], ['t1', 'Identified']]);
    component.openCreateTechTalk();
    component.saveTechTalk({ topic: 'x' } as never);
    component.openEditTechTalk(talk as never);
    component.saveTechTalk({ id: 'x1', topic: 'x' } as never);

    component.onConfirmDeleteTechDebt();
    component.onConfirmDeleteTechTalk();
    component.quickDeleteTechDebt(debt as never, click);
    component.onCancelDeleteTechDebt();
    component.quickDeleteTechTalk(talk as never, click);
    component.onCancelDeleteTechTalk();
    expect([component.debtToDelete(), component.talkToDelete()]).toEqual([null, null]);
    component.deleteTechDebt('t1');
    component.deleteTechTalk('x1');
    expect([calls[2].calls.count(), calls[6].calls.count()]).toEqual([0, 0]);
    component.onConfirmDeleteTechDebt();
    component.onConfirmDeleteTechTalk();
    component.deleteTechDebt('unsaved');
    component.deleteTechTalk('unsaved');
    expect(calls.map(call => call.calls.count())).toEqual([1, 1, 2, 2, 1, 1, 2]);
  });
});
