import { fakeAsync, tick } from '@angular/core/testing';
import { SquadHarness } from '../../testing/squad-harness.spec';
import { ANNA, BOB, EVE, SPRINT, ids } from '../../testing/squad-data.spec';
import { StandupFeedComponent } from './components/standup-feed/standup-feed.component';
import { StandupScribeModalComponent } from './components/standup-scribe-modal/standup-scribe-modal.component';
import { StandupTimerComponent } from './components/standup-timer/standup-timer.component';
import { StandupComponent } from './standup.component';

let squad: SquadHarness;

describe('Standup screens', () => {
  beforeEach(() => (squad = new SquadHarness()));
  afterEach(() => localStorage.clear());

  it('offers voice capture only when the server can do it', () => {
    spyOn(console, 'error');
    const { component, fixture } = squad.render(StandupComponent);
    squad.http.expectNone('/api/standup-scribe/status');
    const status = () => { fixture.detectChanges(); return squad.http.expectOne('/api/standup-scribe/status'); };
    squad.asScrumMaster();
    status().flush({ draftingAvailable: true });
    expect(component.scribeAvailable()).toBeTrue();
    squad.state.lockSmSession();
    fixture.detectChanges();
    squad.asScrumMaster();
    status().flush('no', { status: 500, statusText: 'x' });
    expect(component.scribeAvailable()).toBeFalse();
  });

  it('keeps the voice dialog open with its result after saving', () => {
    const { component } = squad.render(StandupComponent);
    const refresh = spyOn(squad.state, 'refreshAllData');
    component.openVoiceScribe();
    component.onScribeLogged(0);
    component.onScribeLogged(1);
    component.onScribeLogged(2);
    expect(component.showScribeModal()).toBeTrue();
    expect(refresh).toHaveBeenCalledTimes(2);
    expect(squad.success.calls.allArgs().map(args => args[1])).toEqual(['1 update captured from the call.', '2 updates captured from the call.']);
  });

  it('runs the timer from speaker to speaker', fakeAsync(() => {
    squad.load({ members: [ANNA, BOB] });
    const { component, fixture } = squad.render(StandupComponent);
    component.toggleTimer();
    component.startTimer();
    tick(2000);
    expect([component.timerSeconds(), component.timerRunning()]).toEqual([118, true]);
    component.timerSeconds.set(0);
    tick(1000);
    expect([component.currentSpeakerIndex(), component.timerSeconds(), component.timerRunning()]).toEqual([1, 120, false]);
    component.toggleTimer();
    component.toggleTimer();
    expect(component.timerRunning()).toBeFalse();
    component.selectSpeaker(0);
    squad.load({ members: [] });
    component.nextSpeaker();
    expect(component.currentSpeakerIndex()).toBe(0);
    component.startTimer();
    fixture.destroy();
  }));

  it('saves, edits and deletes entries', () => {
    squad.load({ members: [ANNA], sprints: [SPRINT] });
    const { component } = squad.render(StandupComponent);
    const submit = spyOn(squad.state, 'submitStandup');
    const update = spyOn(squad.state, 'updateStandup');
    const remove = spyOn(squad.state, 'deleteStandup');
    const entry = { teamMemberId: 'm1', yesterdaySummary: 'a', todayPlan: 'b', blockersText: 'c', moodScore: 3 };

    component.openCreateStandup();
    component.onSaveStandup(entry);
    expect(submit).toHaveBeenCalledOnceWith({ ...entry, sprintId: 's1' });
    component.openEditStandup({ id: 'd1', sprintId: 's9' } as never);
    component.onSaveStandup({ ...entry, teamMemberId: 'gone' });
    component.openEditStandup({ id: 'd2' } as never);
    component.onSaveStandup(entry);
    expect(update.calls.allArgs().map(([id, saved]) => [id, saved.sprintId])).toEqual([['d1', 's9'], ['d2', 's1']]);
    component.onDeleteStandup('d1');
    expect(remove).toHaveBeenCalledOnceWith('d1');
  });

  it('pages and filters the feed', () => {
    squad.load({ members: [ANNA, EVE], standups: Array.from({ length: 6 }, (_, index) => ({ id: `d${index}`, teamMemberId: index === 5 ? 'm9' : 'm1', sprintId: index === 0 ? 's1' : 's2' })) });
    const { component } = squad.render(StandupFeedComponent);
    const remove = spyOn(squad.state, 'deleteStandup');
    expect([component.totalPages(), component.contributingMembers().length]).toEqual([2, 2]);
    component.setPage(3);
    component.setPage(2);
    expect(ids(component.paginatedStandups())).toEqual(['d5']);
    component.onConfirmDelete();
    component.onDeleteStandup({ id: 'd5' } as never);
    component.onCancelDelete();
    component.onDeleteStandup({ id: 'd5' } as never);
    component.onConfirmDelete();
    expect([component.currentPage(), remove.calls.count()]).toEqual([1, 1]);

    squad.inSquad('A');
    expect(component.filteredStandups().length).toBe(5);
    component.selectedSprintId.set('s1');
    component.selectedMemberId.set('m1');
    expect(ids(component.filteredStandups())).toEqual(['d0']);
    const edited = jasmine.createSpy('edited');
    component.editStandup.subscribe(edited);
    component.onEditStandup({ id: 'd0' } as never);
    expect(edited).toHaveBeenCalled();
  });

  it('shows somebody even when the speaker index is out of range', () => {
    const speaker = (members: object[], currentSpeakerIndex: number) => squad.render(StandupTimerComponent, { members, currentSpeakerIndex }).component.currentSpeaker?.id;
    expect([speaker([], 0), speaker([ANNA], 5), speaker([ANNA, BOB], 1)]).toEqual([undefined, 'm1', 'm2']);
  });

  it('captures, edits and logs a transcript', async () => {
    spyOn(console, 'error');
    const { component, fixture } = squad.render(StandupScribeModalComponent, { sprintId: 's1' });
    const dialog = component as unknown as Record<string, any>;
    const start = spyOn(dialog['capture'], 'start').and.resolveTo();
    const stop = spyOn(dialog['capture'], 'stop');
    const logged: number[] = [];
    component.standupsLogged.subscribe(count => logged.push(count));

    await dialog['beginCapture']();
    expect(dialog['stage']()).toBe('consent');
    dialog['hasConfirmedSquadWasTold'].set(true);
    await dialog['beginCapture']();
    await dialog['toggleCapture']();
    expect(start).toHaveBeenCalledTimes(2);
    spyOn(dialog['capture'], 'isCapturing').and.returnValue(true);
    await dialog['toggleCapture']();
    expect(stop).toHaveBeenCalledTimes(1);

    dialog['beginManualEntry']();
    dialog['logStandups']();
    squad.http.expectNone('/api/standup-scribe/auto-log');
    dialog['onTranscriptEdited']('Anna: yesterday I finished the login page and today I test it.');
    dialog['logStandups']();
    dialog['logStandups']();
    squad.http.expectOne('/api/standup-scribe/auto-log').flush('no', { status: 500, statusText: 'x' });
    expect(dialog['loggingError']()).toContain('could not be logged');
    dialog['logStandups']();
    squad.http.expectOne('/api/standup-scribe/auto-log').flush({ savedCount: 1, savedMemberNames: ['Anna'], skippedSpeakers: ['Guest'], wasModelGenerated: true });
    fixture.detectChanges();
    expect(logged).toEqual([1]);
    expect(fixture.nativeElement.textContent).toContain('Guest');

    const closed = jasmine.createSpy('closed');
    component.closed.subscribe(closed);
    dialog['close']();
    expect(closed).toHaveBeenCalled();
  });
});
