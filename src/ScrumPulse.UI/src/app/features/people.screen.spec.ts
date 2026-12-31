import { SquadHarness } from '../testing/squad-harness.spec';
import { ANNA, EVE, SPRINT, ids } from '../testing/squad-data.spec';
import { BlockersComponent } from './blockers/blockers.component';
import { KudosComponent } from './kudos/kudos.component';
import { ReviewsComponent } from './reviews/reviews.component';

let squad: SquadHarness;

describe('Kudos, reviews and blockers', () => {
  beforeEach(() => (squad = new SquadHarness()));
  afterEach(() => localStorage.clear());

  it('shows kudos to or from the squad and sends new ones', () => {
    squad.load({ members: [ANNA, EVE], kudos: [{ id: 'k1', senderId: 'm1', receiverId: 'm9', badge: 'ProblemSolver', message: 'x' }, { id: 'k2', senderId: 'm9', receiverId: 'm1', badge: 'TeamPlayer', message: 'y' }, { id: 'k3', senderId: 'm9', receiverId: 'm9', badge: 'Unknown', message: 'z' }] });
    const { component } = squad.render(KudosComponent);
    const send = spyOn(squad.state, 'giveKudos');
    expect(component.filteredKudos().length).toBe(3);
    squad.inSquad('A');
    expect(ids(component.filteredKudos())).toEqual(['k1', 'k2']);

    component.onSaveKudos({ senderId: '', receiverId: 'm1', badge: 'ProblemSolver', message: 'x' });
    component.onSaveKudos({ senderId: 'm9', receiverId: 'm1', badge: 'ProblemSolver', message: 'x' });
    component.onSaveKudos({ senderId: 'm1', receiverId: 'gone', badge: 'ProblemSolver', message: 'x' });
    expect(send).toHaveBeenCalledTimes(2);
    expect([{}, { reactionEmojis: { star: 2 } }, { reactionEmojis: {} }].map(card => component.getReactionCount(card as never, 'star'))).toEqual([0, 2, 0]);
  });

  it('saves and deletes reviews of the squad', () => {
    squad.asScrumMaster().load({ members: [ANNA, EVE], reviews: [{ id: 'f1', teamMemberId: 'm1' }, { id: 'f2', teamMemberId: 'm9' }, { id: 'f3' }] });
    const { component } = squad.render(ReviewsComponent);
    const calls = (['submitFeedback', 'updateMonthlyFeedback', 'deleteMonthlyFeedback'] as const).map(name => spyOn(squad.state, name));
    expect(component.squadFeedbacks().length).toBe(3);
    squad.inSquad('A');
    expect(ids(component.squadFeedbacks())).toEqual(['f1']);

    component.onOpenCreateModal();
    component.onSaveFeedback({ teamMemberId: 'm1' } as never);
    component.onOpenEditModal({ id: 'f1' } as never);
    component.onSaveFeedback({ teamMemberId: 'gone' } as never);
    component.onConfirmDeleteFeedback();
    component.onPromptDeleteFeedback({ id: 'f1' } as never);
    component.onConfirmDeleteFeedback();
    component.onDeleteFromModal('f1');
    expect(calls.map(call => call.calls.count())).toEqual([1, 1, 2]);
    expect(component.showFeedbackModal()).toBeFalse();
  });

  it('keeps the sprint and reporter of an edited blocker', () => {
    squad.load({ members: [ANNA], sprints: [SPRINT] });
    const { component } = squad.render(BlockersComponent);
    const update = spyOn(squad.state, 'updateBlocker');
    const create = spyOn(squad.state, 'createBlocker');
    const resolve = spyOn(squad.state, 'resolveBlocker');
    const data = { title: 'x', description: 'y', category: 'TechLeadArchitecture', slaHoursLimit: 4, blockedHours: 0 } as const;

    component.onSaveBlocker(data);
    expect(create).toHaveBeenCalledOnceWith({ ...data, blockedHours: 0, sprintId: 's1', raisedById: 'm1' });
    component.selectedBlockerForEdit.set({ id: 'b1', sprintId: 's9', raisedById: 'm9' } as never);
    component.onSaveBlocker({ ...data, blockedHours: 2 });
    component.selectedBlockerForEdit.set({ id: 'b2' } as never);
    component.onSaveBlocker(data);
    expect(update.calls.allArgs().map(([id, saved]) => [id, saved.sprintId, saved.raisedById, saved.blockedHours])).toEqual([['b1', 's9', 'm9', 2], ['b2', 's1', 'm1', 0]]);
    component.onConfirmResolve({ id: 'b1', notes: 'Done' });
    expect(resolve).toHaveBeenCalledOnceWith('b1', 'Done', undefined);
  });
});
