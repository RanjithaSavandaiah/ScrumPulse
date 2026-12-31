import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting, HttpTestingController } from '@angular/common/http/testing';
import { Store, provideStore } from '@ngrx/store';
import { ScrumStateService } from './scrum-state.service';
import { InsightsService } from './insights.service';
import { appReducers } from '../state';
import { BlockerActions } from '../state/blockers/blockers.actions';
import { Team, TeamMember } from '../models/scrum.models';

describe('ScrumStateService (Modular NgRx Facade)', () => {
  let service: ScrumStateService;
  let httpMock: HttpTestingController;
  let store: Store;

  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({
      providers: [
        ScrumStateService,
        provideHttpClient(),
        provideHttpClientTesting(),
        provideStore(appReducers)
      ]
    });
    service = TestBed.inject(ScrumStateService);
    httpMock = TestBed.inject(HttpTestingController);
    store = TestBed.inject(Store);

    service.loadTeams();
    const request = httpMock.expectOne('/api/teams');
    request.flush([]);
  });

  afterEach(() => {
    httpMock.verify();
    localStorage.clear();
  });

  it('should be created and expose reactive signals for state slices', () => {
    expect(service).toBeTruthy();
    expect(service.sprints()).toEqual([]);
    expect(service.members()).toEqual([]);
    expect(service.workItems()).toEqual([]);
    expect(service.prLogs()).toEqual([]);
    expect(service.currentRole()).toBe('Developer');
    expect(service.isDarkMode()).toBeTrue();
  });

  it('should update role and persist to state when setCurrentRole is called', () => {
    service.setCurrentRole('ScrumMaster');
    expect(service.currentRole()).toBe('ScrumMaster');

    service.setCurrentRole('QaEngineer');
    expect(service.currentRole()).toBe('QaEngineer');
  });

  it('should toggle dark mode via store dispatch', () => {
    spyOn(store, 'dispatch');
    service.toggleDarkMode();
    expect(store.dispatch).toHaveBeenCalled();
  });

  it('should verify and unlock SM session via API endpoint', () => {
    expect(service.isSmAuthenticated()).toBeFalse();

    service.verifyAndUnlockSm('1234').subscribe(success => {
      expect(success).toBeTrue();
      expect(service.isSmAuthenticated()).toBeTrue();
      expect(service.currentRole()).toBe('ScrumMaster');
    });

    const request = httpMock.expectOne('/api/auth/verify-pin');
    expect(request.request.method).toBe('POST');
    request.flush({ success: true, message: 'Authenticated' });

    service.lockSmSession();
    expect(service.isSmAuthenticated()).toBeFalse();
    expect(service.currentRole()).toBe('Developer');
  });

  it('should create and join teams via HTTP API', () => {
    const mockTeam: Team = {
      id: 'team-phoenix',
      name: 'Phoenix Squad',
      slug: 'phoenix-squad',
      description: 'Core platform engineering',
      joinCode: 'PHX-101',
      isActive: true,
      createdAtUtc: '2026-09-01T00:00:00Z'
    };

    service.createTeam({ name: 'Phoenix Squad', description: 'Core platform engineering' }).subscribe(response => {
      expect(response.name).toBe('Phoenix Squad');
      expect(service.teams()).toContain(mockTeam);
      expect(service.currentTeam()).toEqual(mockTeam);
    });

    const createReq = httpMock.expectOne('/api/teams');
    expect(createReq.request.method).toBe('POST');
    createReq.flush(mockTeam);
    httpMock.expectOne('/api/auth/session').flush({ isAuthenticated: false });

    service.joinTeam({ joinCode: 'PHX-101', displayName: 'Anna' }).subscribe(response => {
      expect(response.joinCode).toBe('PHX-101');
    });

    // auth/join is the endpoint that creates a session; without one every later call is refused.
    const joinReq = httpMock.expectOne('/api/auth/join');
    expect(joinReq.request.method).toBe('POST');
    joinReq.flush({ isAuthenticated: true, teamId: mockTeam.id, memberName: null });
    httpMock.expectOne('/api/teams').flush([mockTeam]);
  });

  it('should call compareSprints and team performance API endpoints', () => {
    TestBed.inject(InsightsService).compareSprints('sp-1', 'sp-2').subscribe();
    const compReq = httpMock.expectOne('/api/executive-reports/compare?sprintA=sp-1&sprintB=sp-2');
    expect(compReq.request.method).toBe('GET');
    compReq.flush({});

    TestBed.inject(InsightsService).getTeamPerformanceSummary(6).subscribe();
    const perfReq = httpMock.expectOne('/api/team-performance/summary?sprintCount=6');
    expect(perfReq.request.method).toBe('GET');
    perfReq.flush({});

    TestBed.inject(InsightsService).getTeamHighlights(6).subscribe();
    const highReq = httpMock.expectOne('/api/team-performance/highlights?sprintCount=6');
    expect(highReq.request.method).toBe('GET');
    highReq.flush([]);

    TestBed.inject(InsightsService).getGrowthTrend(8).subscribe();
    const growthReq = httpMock.expectOne('/api/team-performance/growth-trend?sprintCount=8');
    expect(growthReq.request.method).toBe('GET');
    growthReq.flush([]);

    TestBed.inject(InsightsService).getVelocityTrend(6).subscribe();
    const velReq = httpMock.expectOne('/api/executive-reports/velocity-trend?count=6');
    expect(velReq.request.method).toBe('GET');
    velReq.flush({});

    TestBed.inject(InsightsService).getSprintHealth('sp-1').subscribe();
    const healthReq = httpMock.expectOne('/api/executive-reports/sprint/sp-1/health');
    expect(healthReq.request.method).toBe('GET');
    healthReq.flush({});
  });

  it('calls the chat and suggestion endpoints', () => {
    TestBed.inject(InsightsService).askCopilot('Suggest sprint goal').subscribe();
    const askReq = httpMock.expectOne('/api/aicoach/ask');
    expect(askReq.request.method).toBe('POST');
    askReq.flush({ answer: 'Deliver high value', suggestedFollowUps: [], timestampUtc: '' });

    TestBed.inject(InsightsService).generateAiSuggestions('Individual', 'm-1').subscribe();
    const sugReq = httpMock.expectOne('/api/aicoach/suggest');
    expect(sugReq.request.method).toBe('POST');
    sugReq.flush({});

    TestBed.inject(InsightsService).getIndividualAi('m-1').subscribe();
    httpMock.expectOne('/api/aicoach/suggest').flush({});

    TestBed.inject(InsightsService).getProjectAi('sp-1').subscribe();
    httpMock.expectOne('/api/aicoach/suggest').flush({});

    TestBed.inject(InsightsService).getCompanyAi().subscribe();
    httpMock.expectOne('/api/aicoach/suggest').flush({});
  });

  it('should assign member squad and dispatch loadTeamMembers', () => {
    spyOn(store, 'dispatch');
    const mockMember: TeamMember = {
      id: 'm-1',
      name: 'Bob',
      email: 'bob@test.com',
      role: 'Developer',
      avatar: '',
      location: 'BLR',
      timeZone: 'IST',
      activeWipLimit: 3,
      teamId: 'team-phoenix'
    };

    service.assignMemberSquad('m-1', 'team-phoenix').subscribe(response => {
      expect(response.teamId).toBe('team-phoenix');
      expect(store.dispatch).toHaveBeenCalled();
    });

    const squadReq = httpMock.expectOne('/api/teammembers/m-1/squad');
    expect(squadReq.request.method).toBe('PUT');
    squadReq.flush(mockMember);
  });

  it('should dispatch store actions for CRUD operations cleanly', () => {
    spyOn(store, 'dispatch');

    service.createWorkItem({ title: 'Task 1' } as never);
    service.updateWorkItem('wi-1', { title: 'Task 1 Updated' } as never);
    service.deleteWorkItem('wi-1');
    service.advanceStage('wi-1', 'Done');
    service.updateQualityGates('wi-1', {} as never);

    service.createBlocker({ title: 'Blocker 1' } as never);
    service.updateBlocker('blk-1', { title: 'Updated' } as never);
    service.deleteBlocker('blk-1');
    service.resolveBlocker('blk-1', 'Fixed');

    service.submitStandup({} as never);
    service.updateStandup('std-1', {} as never);
    service.deleteStandup('std-1');

    service.submitLeave({} as never);
    service.updateLeave('lv-1', {} as never);
    service.deleteLeave('lv-1');

    service.submitFeedback({} as never);
    service.updateMonthlyFeedback('fb-1', {} as never);
    service.deleteMonthlyFeedback('fb-1');

    service.createRetroCard({} as never);
    service.updateRetroCard('rc-1', {} as never);
    service.deleteRetroCard('rc-1');
    service.voteRetroCard('rc-1');
    service.createRetroAction({} as never);
    service.updateRetroAction('ra-1', {} as never);
    service.deleteRetroAction('ra-1');
    service.toggleRetroAction('ra-1');

    service.giveKudos({} as never);
    service.addKudosReaction('kd-1', 'like');

    service.createTechDebt({} as never);
    service.updateTechDebt('td-1', {} as never);
    service.deleteTechDebt('td-1');
    service.resolveTechDebt('td-1');

    service.logTechTalk({} as never);
    service.updateTechTalk('tt-1', {} as never);
    service.deleteTechTalk('tt-1');

    expect(store.dispatch).toHaveBeenCalled();
  });

  it('should configure team quality gates via HTTP and update current team criteria signals', () => {
    const initialTeam: Team = {
      id: 'team-omega',
      name: 'Omega Squad',
      slug: 'omega-squad',
      description: 'Core engineering squad',
      joinCode: 'OMEGA1',
      isActive: true,
      createdAtUtc: '2026-01-01T00:00:00Z'
    };
    service.currentTeam.set(initialTeam);

    const dorCriteria = [{ id: 'dor-custom', label: 'Custom Ready Gate', isRequired: true }];
    const dodCriteria = [{ id: 'dod-custom', label: 'Custom Done Gate', isRequired: false }];

    const updatedTeam: Team = {
      ...initialTeam,
      dorCriteria,
      dodCriteria
    };

    service.configureTeamQualityGates('team-omega', dorCriteria, dodCriteria).subscribe(response => {
      expect(response.dorCriteria?.length).toBe(1);
      expect(response.dorCriteria?.[0].label).toBe('Custom Ready Gate');
    });

    const request = httpMock.expectOne('/api/teams/team-omega/quality-gates');
    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual({ dorCriteria, dodCriteria });
    request.flush(updatedTeam);

    expect(service.currentTeam()?.id).toBe('team-omega');
    expect(service.currentTeamDorCriteria().length).toBe(1);
    expect(service.currentTeamDorCriteria()[0].label).toBe('Custom Ready Gate');
    expect(service.currentTeamDodCriteria().length).toBe(1);
    expect(service.currentTeamDodCriteria()[0].label).toBe('Custom Done Gate');
  });

  it('should compute executiveReport blocker hours and drag narrative when blockers exist', () => {
    const mockBlockers = [
      {
        id: 'b-1',
        title: 'CI Build Failure',
        description: 'Agent pool offline',
        category: 'EnvironmentAccess',
        slaHoursLimit: 4,
        hoursWaiting: 5,
        blockedHours: 16,
        isResolved: false,
        isSlaBreached: true,
        raisedById: 'm-1',
        raisedAtUtc: new Date().toISOString()
      },
      {
        id: 'b-2',
        title: 'DB Connection Limit',
        description: 'Connection pool exhausted',
        category: 'EnvironmentAccess',
        slaHoursLimit: 4,
        hoursWaiting: 2,
        blockedHours: 8,
        isResolved: true,
        isSlaBreached: false,
        raisedById: 'm-1',
        raisedAtUtc: new Date().toISOString()
      }
    ];

    store.dispatch(BlockerActions.loadBlockersSuccess({ blockers: mockBlockers as any }));

    const report = service.executiveReport();
    expect(report).toBeTruthy();
    expect(report?.totalBlockedHours).toBe(24);
    expect(report?.lostStoryPointsCapacity).toBe(3); // 24 / 8 = 3 pts
    expect(report?.blockerCapacityImpactSummary).toContain('Blockers cost 24 hours');
  });

  it('should compute executiveReport with zero blocker drag when no blockers have blocked hours', () => {
    store.dispatch(BlockerActions.loadBlockersSuccess({ blockers: [] }));

    const report = service.executiveReport();
    expect(report).toBeTruthy();
    expect(report?.totalBlockedHours).toBe(0);
    expect(report?.lostStoryPointsCapacity).toBe(0);
    expect(report?.blockerCapacityImpactSummary).toContain('No hours were lost');
  });

  it('should reset in-memory items when clearAllData is called', () => {
    store.dispatch(BlockerActions.loadBlockersSuccess({
      blockers: [{ id: 'b-temp', title: 'Test', description: 'Temp', category: 'Testing', slaHoursLimit: 8, isResolved: false, isSlaBreached: false } as any]
    }));
    expect(service.blockers().length).toBe(1);

    service.clearAllData();
    expect(service.blockers().length).toBe(0);
    expect(service.workItems().length).toBe(0);
    expect(service.sprints().length).toBe(0);
    expect(service.members().length).toBe(0);
  });
});
