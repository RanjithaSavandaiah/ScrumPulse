import { HttpTestingController } from '@angular/common/http/testing';
import { ScrumStateService } from './scrum-state.service';
import { StoreHarness } from '../../testing/store-harness.spec';

describe('Choosing a squad', () => {
  let store: StoreHarness;
  let service: ScrumStateService;
  let http: HttpTestingController;

  beforeEach(() => {
    store = new StoreHarness();
    ({ service, http } = store);
  });

  afterEach(() => store.finish());

  const ids = (list: readonly { id: string }[]) => list.map(item => item.id);

  const squads = [{ id: 'A', name: 'Alpha' }, { id: 'B', name: 'Beta' }];

  function loadTeams(sessionTeamId: string | null = null): void {
    service.loadTeams();
    http.expectOne('/api/teams').flush(squads);
    http.match('/api/auth/session').forEach(request => request.flush({ isAuthenticated: !!sessionTeamId, teamId: sessionTeamId }));
    store.answerAll(request => request.flush([]));
  }

  it('starts with the first squad, then remembers the choice', () => {
    loadTeams();
    expect(service.currentTeam()?.id).toBe('A');

    service.selectTeam(squads[1] as never);
    store.answerAll(request => request.flush([]));
    service.currentTeam.set(null);
    loadTeams();
    expect(service.currentTeam()?.id).toBe('B');

    service.selectTeam(null);
    store.answerAll(request => request.flush([]));
    loadTeams();
    expect(service.currentTeam()).toBeNull();
  });

  it('opens the squad of the session, whatever was on screen last', () => {
    localStorage.setItem('scrumpulse_current_team_id', 'A');

    loadTeams('b');

    expect(service.currentTeam()?.id).toBe('B');
  });

  it('shows what a reloaded list says about the squad on screen', () => {
    loadTeams('A');

    service.loadTeams();
    http.expectOne('/api/teams').flush([{ ...squads[0], joinCode: 'NOWVISIBLE' }, squads[1]]);
    http.expectOne('/api/auth/session').flush({ isAuthenticated: true, teamId: 'A' });

    expect(service.currentTeam()?.joinCode).toBe('NOWVISIBLE');
  });

  it('opens a squad as the newest list describes it', () => {
    loadTeams('A');
    service.switchTeam(squads[1] as never).subscribe();
    const session = http.expectOne('/api/auth/session');

    service.loadTeams();
    http.expectOne('/api/teams').flush([squads[0], { ...squads[1], joinCode: 'NOWVISIBLE' }]);
    session.flush({ isAuthenticated: true, teamId: 'B' });
    store.answerAll(request => request.flush([]));

    expect(service.currentTeam()?.joinCode).toBe('NOWVISIBLE');
  });

  it('ignores the answer to an earlier request for the list', () => {
    service.loadTeams();
    service.loadTeams();
    const [early, late] = http.match('/api/teams');
    late.flush([{ ...squads[0], joinCode: 'NOWVISIBLE' }]);
    if (!early.cancelled) early.flush(squads);
    http.match('/api/auth/session').forEach(request => request.flush({ isAuthenticated: true, teamId: 'A' }));
    store.answerAll(request => request.flush([]));

    expect(service.teams()[0].joinCode).toBe('NOWVISIBLE');
  });

  it('keeps the squad somebody chose while the list was still loading', () => {
    loadTeams('A');

    service.loadTeams();
    http.expectOne('/api/teams').flush(squads);
    const lateAnswer = http.expectOne('/api/auth/session');
    service.selectTeam(squads[1] as never);
    store.answerAll(request => request.flush([]));
    lateAnswer.flush({ isAuthenticated: true, teamId: 'A' });

    expect(service.currentTeam()?.id).toBe('B');
  });

  it('falls back to the last squad when the session cannot be read', () => {
    spyOn(console, 'error');
    service.loadTeams();
    http.expectOne('/api/teams').flush(squads);
    http.expectOne('/api/auth/session').flush(null, { status: 500, statusText: 'Server Error' });
    store.answerAll(request => request.flush([]));

    expect(service.currentTeam()?.id).toBe('A');
  });

  it('moves the session of a Scrum Master along, and refuses everybody else', () => {
    const beta = squads[1] as never;
    const refused = jasmine.createSpy('refused');
    const session = (role: string, teamId = 'A') => http.expectOne('/api/auth/session').flush({ isAuthenticated: true, teamId, role });

    service.switchTeam(beta).subscribe({ error: refused });
    session('Developer');
    expect(refused).toHaveBeenCalledOnceWith(new Error('Enter the join code of Beta to open it.'));
    expect(service.currentTeam()).toBeNull();

    service.switchTeam(beta).subscribe();
    session('ScrumMaster');
    http.expectOne({ method: 'PUT', url: '/api/auth/squad/B' }).flush({});
    expect(service.currentTeam()?.id).toBe('B');

    service.switchTeam(beta).subscribe();
    session('Developer', 'B');
    http.expectNone('/api/auth/squad/B');
    store.answerAll(request => request.flush([]));
  });

  it('ignores a remembered squad that no longer exists', () => {
    localStorage.setItem('scrumpulse_current_team_id', 'gone');

    loadTeams();

    expect(service.currentTeam()).toBeNull();
  });

  it('shows and adds members of the chosen squad only', () => {
    service.currentTeam.set({ id: 'A' } as never);
    service.createTeamMember({ name: 'Bob' });
    const request = http.expectOne('/api/teammembers');
    expect(request.request.body.teamId).toBe('A');
    request.flush({ id: 'm2', name: 'Bob', teamId: 'a ' });

    expect(ids(service.squadMembers())).toEqual(['m2']);
  });

  it('restores a saved role, except Scrum Master, which needs the PIN again', () => {
    localStorage.setItem('scrumpulse_current_role', 'QaEngineer');
    loadTeams();
    expect(service.currentRole()).toBe('QaEngineer');

    localStorage.setItem('scrumpulse_current_role', 'ScrumMaster');
    loadTeams();
    expect(service.currentRole()).toBe('QaEngineer');
  });

  it('keeps working when the browser blocks storage', () => {
    const warn = spyOn(console, 'warn');
    const blocked = () => { throw new Error('blocked'); };
    spyOn(Storage.prototype, 'getItem').and.callFake(blocked);
    spyOn(Storage.prototype, 'setItem').and.callFake(blocked);

    loadTeams();
    service.setCurrentRole('QaEngineer');

    expect(service.currentTeam()?.id).toBe('A');
    expect(service.currentRole()).toBe('QaEngineer');
    expect(warn).toHaveBeenCalled();
  });

  it('updates the squad after its code or gates change', () => {
    service.teams.set(squads as never);
    service.currentTeam.set(squads[0] as never);

    service.changeJoinCode('A').subscribe();
    http.expectOne('/api/teams/A/join-code').flush({ id: 'A', name: 'Alpha', joinCode: 'NEW' });
    expect(service.currentTeam()?.joinCode).toBe('NEW');

    service.changeJoinCode('B').subscribe();
    http.expectOne('/api/teams/B/join-code').flush({ id: 'B', name: 'Beta', joinCode: 'OTHER' });
    service.configureTeamQualityGates('B', [], []).subscribe();
    http.expectOne('/api/teams/B/quality-gates').flush({ id: 'B', name: 'Beta 2' });
    expect(service.currentTeam()?.id).toBe('A');
    expect(service.teams().map(team => team.name)).toEqual(['Alpha', 'Beta 2']);
  });

  it('adds a joined squad once and drops Scrum Master access', () => {
    service.isSmAuthenticated.set(true);

    for (let visit = 0; visit < 2; visit++) {
      service.joinTeam({ joinCode: 'CODE' } as never).subscribe();
      http.expectOne('/api/auth/join').flush({ teamId: 'B' });
      http.expectOne('/api/teams').flush([squads[1]]);
      store.answerAll(request => request.flush([]));
    }

    expect(service.isSmAuthenticated()).toBeFalse();
    expect(ids(service.teams())).toEqual(['B']);
  });
});
