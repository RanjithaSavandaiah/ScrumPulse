import { SquadHarness } from '../../testing/squad-harness.spec';
import { ANNA, EVE, SPRINT, ids } from '../../testing/squad-data.spec';
import { RetroActionModalComponent } from './components/retro-action-modal/retro-action-modal.component';
import { RetroComponent } from './retro.component';

let squad: SquadHarness;

describe('RetroComponent', () => {
  beforeEach(() => (squad = new SquadHarness()));
  afterEach(() => localStorage.clear());

  const cards = [{ id: 'c1', category: 'WentWell', authorId: 'm1', sprintId: 's1', content: 'x' }, { id: 'c2', category: 'WentWell', content: 'y' }, { id: 'c3', category: 'Ideas', authorId: 'm9', content: 'z' }];
  const actions = [{ id: 'a1', title: 'One', assigneeId: 'm1', sprintId: 's1' }, { id: 'a2', title: 'Two' }, { id: 'a3', title: 'Three', assigneeId: 'm9' }];

  it('shows the active sprint first, then whatever is chosen', () => {
    squad.load({ sprints: [SPRINT], members: [ANNA, EVE], cards, actions });
    const { component } = squad.render(RetroComponent);
    expect(component.selectedSprintObj()?.id).toBe('s1');
    expect([ids(component.filteredCards()), ids(component.filteredActions())]).toEqual([['c1'], ['a1']]);

    component.selectedSprintId.set('ALL');
    expect(component.selectedSprintObj()).toBeNull();
    squad.inSquad('A');
    expect([ids(component.filteredCards()), ids(component.filteredActions())]).toEqual([['c1', 'c2'], ['a1', 'a2']]);
    expect(ids(component.getCardsByCategory('WentWell'))).toEqual(['c1', 'c2']);
    component.selectedSprintId.set('gone');
    expect(component.selectedSprintObj()).toBeNull();
  });

  it('saves cards without inventing an author', () => {
    squad.load({ sprints: [SPRINT], members: [ANNA] });
    const { component } = squad.render(RetroComponent);
    const create = spyOn(squad.state, 'createRetroCard');
    const update = spyOn(squad.state, 'updateRetroCard');
    const remove = spyOn(squad.state, 'deleteRetroCard');
    const card = { category: 'DidntGoWell', authorId: '', content: 'x', isAnonymous: true } as const;

    component.onOpenAddCard();
    component.onSaveRetroCard(card);
    component.selectedSprintId.set('ALL');
    component.onSaveRetroCard({ ...card, authorId: 'm1' });
    expect(create.calls.allArgs().map(([saved]) => [saved.sprintId, saved.authorId])).toEqual([['s1', null], ['s1', 'm1']]);
    component.onEditCard({ id: 'c1', sprintId: 's9' } as never);
    component.onSaveRetroCard(card);
    expect(update).toHaveBeenCalledOnceWith('c1', { ...card, authorId: null, sprintId: 's9' });

    component.onConfirmDeleteCard();
    component.onDeleteCard({ id: 'c1' } as never);
    component.onCancelDeleteCard();
    component.onDeleteCard({ id: 'c1' } as never);
    component.onConfirmDeleteCard();
    expect(remove).toHaveBeenCalledOnceWith('c1');
  });

  it('checks and saves action items', () => {
    const { component: page } = squad.render(RetroComponent);
    const create = spyOn(squad.state, 'createRetroAction');
    const update = spyOn(squad.state, 'updateRetroAction');
    const remove = spyOn(squad.state, 'deleteRetroAction');
    const open = (action: object | null = null) => {
      if (action) page.onEditAction(action as never);
      else page.onOpenAddAction();
      const { component } = squad.render(RetroActionModalComponent, { action });
      component.save.subscribe(form => page.onSaveAction(form));
      return component;
    };
    const added = open();
    expect(added.draft().assigneeId).toBe('');
    for (const [title, message] of [[' ', 'mandatory'], ['x', 'at least 2'], ['x'.repeat(301), 'exceed 300']]) {
      added.fields.title().value.set(title);
      added.onSubmit();
      expect(added.validationError()).toContain(message);
    }
    added.draft.update(draft => ({ ...draft, title: ' Shorter standups ', dueDate: '' }));
    added.onSubmit();
    expect(create).toHaveBeenCalledOnceWith({ sprintId: undefined, title: 'Shorter standups', assigneeId: null, dueDate: null });
    expect(page.showActionModal()).toBeFalse();

    page.selectedSprintId.set('s1');
    const edited = open({ id: 'a1', title: 'Old', dueDate: '2026-01-05T00:00:00Z', assigneeId: 'm1', isCompleted: true });
    expect(edited.draft().dueDate).toBe('2026-01-05');
    edited.onSubmit();
    expect(update).toHaveBeenCalledOnceWith('a1', { sprintId: 's1', title: 'Old', assigneeId: 'm1', dueDate: '2026-01-05', isCompleted: true });
    open({ id: 'a2', title: 'Old', sprintId: 's2' }).onSubmit();
    expect(update.calls.mostRecent().args[1]).toEqual({ sprintId: 's2', title: 'Old', assigneeId: null, dueDate: null, isCompleted: false });

    page.onConfirmDeleteAction();
    page.onDeleteAction({ id: 'a1' } as never);
    page.onCancelDeleteAction();
    page.onDeleteAction({ id: 'a1' } as never);
    page.onConfirmDeleteAction();
    expect(remove).toHaveBeenCalledOnceWith('a1');
  });
});
