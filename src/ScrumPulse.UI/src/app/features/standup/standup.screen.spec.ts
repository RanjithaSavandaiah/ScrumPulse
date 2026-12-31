import { TestBed, fakeAsync, tick } from '@angular/core/testing';
import { DemoModeService } from '../../demo/demo-mode.service';
import { DEMO } from '../../testing/demo-session.spec';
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

  describe('voice dialog', () => {
    const DRAFT = { teamMemberId: 'm1', yesterdaySummary: 'Login page', todayPlan: 'Tests', blockersText: null, confidence: 0.9 };
    let component: StandupScribeModalComponent;
    let dialog: Record<string, any>;
    let page: HTMLElement;
    let redraw: () => void;

    beforeEach(() => {
      squad.load({ members: [ANNA, BOB] });
      const rendered = squad.render(StandupScribeModalComponent, { sprintId: 's1' });
      component = rendered.component;
      dialog = component as unknown as Record<string, any>;
      page = rendered.fixture.nativeElement;
      redraw = () => rendered.fixture.detectChanges();
    });

    const suggest = (answer: object) => {
      dialog['beginManualEntry']();
      dialog['onTranscriptEdited']('Anna: yesterday I finished the login page and today I test it.');
      dialog['suggestUpdates']();
      squad.http.expectOne('/api/standup-scribe/draft').flush({ drafts: [], unmatchedSpeakers: [], wasModelGenerated: true, ...answer });
      redraw();
    };

    const setPerson = (position: number, value: string) => {
      const person = page.querySelector<HTMLSelectElement>(`#draft-person-${position}`)!;
      person.value = value;
      person.dispatchEvent(new Event('input'));
      person.dispatchEvent(new Event('change'));
      redraw();
    };

    it('records only after the squad was told', async () => {
      const start = spyOn(dialog['capture'], 'start').and.resolveTo();
      const stop = spyOn(dialog['capture'], 'stop');

      await dialog['beginCapture']();
      expect(dialog['stage']()).toBe('consent');
      dialog['hasConfirmedSquadWasTold'].set(true);
      await dialog['beginCapture']();
      await dialog['toggleCapture']();
      expect(start).toHaveBeenCalledTimes(2);
      spyOn(dialog['capture'], 'isCapturing').and.returnValue(true);
      await dialog['toggleCapture']();
      expect(stop).toHaveBeenCalledTimes(1);
    });

    it('takes a prepared transcript in the demo, and does not record', () => {
      TestBed.inject(DemoModeService).open(DEMO);
      redraw();
      expect(page.textContent).toContain('Nothing is recorded or sent');
      expect(page.querySelector('[type=checkbox]')).toBeNull();
      page.querySelector<HTMLButtonElement>('.btn-primary')!.click();
      redraw();
      expect(page.querySelector<HTMLTextAreaElement>('#transcript')!.value).toContain('Iron Man, over to you');
      expect([...page.querySelectorAll('.modal-footer button')].length).toBe(1);
      TestBed.inject(DemoModeService).end();
    });

    it('keeps the transcript when it cannot be split', () => {
      spyOn(console, 'error');
      dialog['beginManualEntry']();
      dialog['suggestUpdates']();
      squad.http.expectNone('/api/standup-scribe/draft');
      dialog['onTranscriptEdited']('Anna: yesterday I finished the login page and today I test it.');
      dialog['suggestUpdates']();
      dialog['suggestUpdates']();
      squad.http.expectOne('/api/standup-scribe/draft').flush('no', { status: 500, statusText: 'x' });
      redraw();
      expect(page.querySelector('[role=alert]')!.textContent).toContain('could not be split');
      expect(page.querySelector<HTMLTextAreaElement>('#transcript')!.value).toContain('login page');
    });

    it('says when a transcript is too long, instead of cutting it off', () => {
      dialog['beginManualEntry']();
      dialog['onTranscriptEdited']('Anna said a lot. '.repeat(900));
      redraw();
      expect(page.querySelector('[role=alert]')!.textContent).toContain('too long');
      expect(page.querySelector<HTMLButtonElement>('.btn-primary')!.disabled).toBeTrue();
    });

    it('saves only what was checked, for the person that was chosen', () => {
      spyOn(console, 'error');
      const logged: number[] = [];
      component.standupsLogged.subscribe(count => logged.push(count));
      suggest({ drafts: [DRAFT, { ...DRAFT, teamMemberId: null, blockersText: 'VPN', confidence: 0.2 }], unmatchedSpeakers: ['Guest'] });

      expect(page.textContent).toContain('Guest');
      expect(page.querySelectorAll('.confidence-badge').length).toBe(1);
      expect(page.querySelector('.btn-primary')!.textContent).toContain('Save 1 update');

      setPerson(1, 'm1');
      dialog['save']();
      redraw();
      expect(page.querySelector('[role=alert]')!.textContent).toContain('same person');
      squad.http.expectNone('/api/standup-scribe/save');

      setPerson(1, 'm2');
      dialog['save']();
      dialog['save']();
      squad.http.expectOne('/api/standup-scribe/save').flush('no', { status: 500, statusText: 'x' });
      redraw();
      expect(page.querySelector('[role=alert]')!.textContent).toContain('could not be saved');

      dialog['save']();
      const request = squad.http.expectOne('/api/standup-scribe/save');
      expect(request.request.body).toEqual({
        sprintId: 's1',
        standups: [
          { teamMemberId: 'm1', yesterdaySummary: 'Login page', todayPlan: 'Tests', blockersText: '' },
          { teamMemberId: 'm2', yesterdaySummary: 'Login page', todayPlan: 'Tests', blockersText: 'VPN' }
        ]
      });
      request.flush({ savedCount: 2 });
      redraw();
      expect(logged).toEqual([2]);
      expect(page.textContent).toContain('Saved 2 updates');
    });

    it('asks for text, unless the update is not saved', () => {
      suggest({ drafts: [DRAFT, { ...DRAFT, teamMemberId: 'm2', yesterdaySummary: ' ', todayPlan: '' }] });
      dialog['save']();
      expect(dialog['errorMessage']()).toContain('no text');
      dialog['backToTranscript']();
      expect([dialog['stage'](), dialog['errorMessage']()]).toEqual(['capture', null]);
      dialog['stage'].set('review');
      redraw();
      setPerson(1, '');
      dialog['save']();
      expect(squad.http.expectOne('/api/standup-scribe/save').request.body.standups.length).toBe(1);
    });

    it('says why there is nothing to check', () => {
      suggest({ unmatchedSpeakers: ['Guest'] });
      expect(page.textContent).toContain('Nobody in the transcript');
      suggest({ drafts: [{ ...DRAFT, teamMemberId: null }], wasModelGenerated: false });
      expect(page.textContent).toContain('assistant was unavailable');
    });

    it('is not closed by a click next to it while there is work in it', () => {
      const closed = jasmine.createSpy('closed');
      component.closed.subscribe(closed);
      const clickBeside = () => page.querySelector<HTMLElement>('.modal-backdrop')!.click();
      suggest({ drafts: [DRAFT] });
      clickBeside();
      expect(closed).not.toHaveBeenCalled();
      dialog['stage'].set('consent');
      clickBeside();
      expect(closed).toHaveBeenCalledTimes(1);
    });
  });

  it('shows the energy only when somebody gave it', () => {
    squad.load({ members: [ANNA] });
    const badges = (moodScore: number) => {
      squad.load({ members: [ANNA], standups: [{ id: 'd1', teamMemberId: 'm1', teamMemberName: 'Anna', moodScore }] });
      return squad.render(StandupFeedComponent, { standups: [{ id: 'd1', teamMemberId: 'm1', teamMemberName: 'Anna', moodScore }] }).fixture.nativeElement.querySelectorAll('.energy-badge').length;
    };
    expect([badges(0), badges(4)]).toEqual([0, 1]);
  });
});
