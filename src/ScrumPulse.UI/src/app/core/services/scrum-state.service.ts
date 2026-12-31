import { computed, effect, inject, signal, untracked, Service } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Store } from '@ngrx/store';
import { Observable, catchError, map, of, switchMap, tap, throwError, Subscription } from 'rxjs';
import { DemoModeService } from '../../demo/demo-mode.service';
import { EMPTY_SQUAD_DATA, LOAD_SQUAD_DATA } from '../state/squad-data.actions';
import { DEFAULT_DOD_CRITERIA, DEFAULT_DOR_CRITERIA } from '../constants/quality-gate-defaults';
import { ApiError } from '../interceptors/error.interceptor';
import {
  AppState,
  SprintActions,
  selectAllSprints,
  selectActiveSprint,
  WorkItemActions,
  selectAllWorkItems,
  PullRequestActions,
  selectPullRequestLogs,
  selectDeveloperPrMetrics,
  TeamMemberActions,
  selectAllMembers,
  selectCurrentRole,
  selectIsDarkMode,
  BlockerActions,
  selectAllBlockers,
  selectActiveBlockersCount,
  StandupActions,
  selectDailyStandups,
  LeaveActions,
  selectTeamLeaves,
  selectPublicHolidays,
  selectSprintCapacity,
  ReviewActions,
  selectMonthlyFeedbacks,
  RetroActions,
  selectRetroCards,
  selectRetroActions,
  KudosActions,
  selectKudos,
  TechHubActions,
  selectTechDebtItems,
  selectTechTalkLogs
} from '../state';
import {
  ExecutiveReport,
  SessionState,
  RoleType,
  Sprint,
  Team,
  CreateTeamRequest,
  JoinTeamRequest,
  TeamMember,
  QualityGateCriterion,
  ConfigureTeamGatesRequest,
  PullRequestLink
} from '../models/scrum.models';
import {
  BlockerRequest,
  KudosRequest,
  HolidaysRequest,
  LeaveRequest,
  PullRequestLogRequest,
  QualityGatesRequest,
  RetroActionRequest,
  RetroCardRequest,
  ReviewRequest,
  StandupRequest,
  TechDebtRequest,
  TechTalkRequest,
  WorkItemRequest
} from '../models/requests';
import { readRole, readSquadId, rememberRole, rememberSquadId } from '../utils/remembered-choices';
import { daysOffForAll } from '../utils/holiday-calendar';
import { buildSprintReport } from '../utils/sprint-report';
import { MemberSessionService } from './member-session.service';

/** These may work in every squad. */
const PRIVILEGED_ROLES: RoleType[] = ['ScrumMaster', 'Cdl', 'AgileCoach'];

@Service()
export class ScrumStateService {
  private readonly store = inject(Store<AppState>);
  private readonly http = inject(HttpClient);
  private readonly demoMode = inject(DemoModeService);
  private readonly memberSession = inject(MemberSessionService);
  private readonly apiUrl = '/api';

  readonly sprints = this.store.selectSignal(selectAllSprints);
  readonly activeSprint = this.store.selectSignal(selectActiveSprint);
  readonly teams = signal<Team[]>([]);
  readonly currentTeam = signal<Team | null>(null);
  private teamsRequest?: Subscription;
  private sessionRequest?: Subscription;

  /** Unknown until the server has answered, because scripts cannot read the session cookie. */
  readonly isSignedIn = signal<boolean | null>(null);

  /** What the button for company accounts says. Null when they are not set up. */
  readonly companySignInName = signal<string | null>(null);

  /** Goes up whenever everything is loaded again, for screens that load something of their own. */
  readonly dataVersion = signal(0);

  readonly currentTeamDorCriteria = computed<QualityGateCriterion[]>(() => {
    const team = this.currentTeam();
    return team?.dorCriteria && team.dorCriteria.length > 0 ? team.dorCriteria : DEFAULT_DOR_CRITERIA;
  });

  readonly currentTeamDodCriteria = computed<QualityGateCriterion[]>(() => {
    const team = this.currentTeam();
    return team?.dodCriteria && team.dodCriteria.length > 0 ? team.dodCriteria : DEFAULT_DOD_CRITERIA;
  });

  readonly members = this.store.selectSignal(selectAllMembers);
  readonly squadMembers = computed(() => {
    const team = this.currentTeam();
    if (!team) return this.members();
    const targetId = team.id.toLowerCase().trim();
    return this.members().filter(member => member.teamId && member.teamId.toLowerCase().trim() === targetId);
  });
  readonly workItems = this.store.selectSignal(selectAllWorkItems);
  readonly blockers = this.store.selectSignal(selectAllBlockers);
  readonly standups = this.store.selectSignal(selectDailyStandups);
  readonly leaves = this.store.selectSignal(selectTeamLeaves);
  readonly holidays = this.store.selectSignal(selectPublicHolidays);

  /** Public holidays of the whole squad, on which nothing moves. */
  readonly squadDaysOff = computed(() => daysOffForAll(this.holidays(), this.squadMembers()));
  readonly capacity = this.store.selectSignal(selectSprintCapacity);
  readonly monthlyFeedbacks = this.store.selectSignal(selectMonthlyFeedbacks);
  readonly retroCards = this.store.selectSignal(selectRetroCards);
  readonly retroActions = this.store.selectSignal(selectRetroActions);
  readonly kudos = this.store.selectSignal(selectKudos);
  readonly techDebt = this.store.selectSignal(selectTechDebtItems);
  readonly techTalks = this.store.selectSignal(selectTechTalkLogs);
  readonly prLogs = this.store.selectSignal(selectPullRequestLogs);
  readonly developerPrMetrics = this.store.selectSignal(selectDeveloperPrMetrics);
  readonly currentRole = this.store.selectSignal(selectCurrentRole);
  readonly isDarkMode = this.store.selectSignal(selectIsDarkMode);

  readonly isSmAuthenticated = signal<boolean>(false);
  readonly isScrumMaster = computed(() => this.currentRole() === 'ScrumMaster' && this.isSmAuthenticated());
  readonly canEditOrDelete = computed(() => this.currentRole() === 'ScrumMaster' && this.isSmAuthenticated());

  readonly activeBlockersCount = this.store.selectSignal(selectActiveBlockersCount);
  readonly currentMember = computed(() => {
    const list = this.members();
    return list.find(member => member.role === this.currentRole()) || list[0] || null;
  });

  readonly executiveReport = computed<ExecutiveReport | null>(() =>
    buildSprintReport(this.activeSprint(), this.workItems(), this.blockers(), this.activeBlockersCount())
  );

  constructor() {
    // Only a Scrum Master may see the 1:1 records.
    effect(() => {
      const canViewFeedback = this.isScrumMaster();
      untracked(() =>
        this.store.dispatch(
          canViewFeedback ? ReviewActions.loadFeedbacks() : ReviewActions.loadFeedbacksSuccess({ feedbacks: [] })
        )
      );
    });

    let previousDemo = this.demoMode.session()?.id;
    effect(() => {
      const demo = this.demoMode.session()?.id;
      if (demo === previousDemo) return;
      previousDemo = demo;
      untracked(() => {
        this.clearAllData();
        this.teams.set([]);
        this.currentTeam.set(null);
        this.isSmAuthenticated.set(false);
        this.isSignedIn.set(null);
        this.store.dispatch(TeamMemberActions.setCurrentRole({ role: readRole() ?? 'Developer' }));
        this.loadSquad();
      });
    });
  }

  /** Loads everything, if somebody is signed in. */
  loadSquad(): void {
    this.checkSession(session => {
      this.loadTeams(session);
      this.refreshAllData();
    });
  }

  /** Without a session the server refuses every request for data, so ask this first. */
  checkSession(whenSignedIn: (session?: SessionState) => void = () => undefined): void {
    this.sessionRequest?.unsubscribe();
    this.sessionRequest = this.memberSession.getSession().subscribe({
      next: session => {
        this.isSignedIn.set(session.isAuthenticated);
        this.companySignInName.set(session.companySignInName ?? null);
        if (session.isAuthenticated) {
          // The company has said that this is a Scrum Master, so there is no PIN to ask for.
          if (session.isCompanyAccount && session.role === 'ScrumMaster') {
            this.isSmAuthenticated.set(true);
            this.setCurrentRole('ScrumMaster');
          }
          whenSignedIn(session);
          return;
        }
        this.clearAllData();
        this.teams.set([]);
        this.currentTeam.set(null);
        this.isSmAuthenticated.set(false);
      },
      error: () => {
        // The screens say what is wrong when they cannot load either.
        this.isSignedIn.set(true);
        whenSignedIn();
      }
    });
  }

  refreshAllData(): void {
    this.dataVersion.update(version => version + 1);
    LOAD_SQUAD_DATA.forEach(action => this.store.dispatch(action));
    if (this.isScrumMaster()) this.store.dispatch(ReviewActions.loadFeedbacks());
  }

  /** For screens that can be opened without the dashboard. */
  loadRosterAndSprints(): void {
    this.store.dispatch(TeamMemberActions.loadTeamMembers());
    this.store.dispatch(SprintActions.loadSprints());
  }

  clearAllData(): void {
    EMPTY_SQUAD_DATA.forEach(action => this.store.dispatch(action));
  }

  loadSprintCapacity(sprintId: string | undefined): void {
    this.store.dispatch(sprintId ? LeaveActions.loadCapacity({ sprintId }) : LeaveActions.loadCapacitySuccess({ capacity: null }));
  }

  // Sprints
  createSprint(sprint: Partial<Sprint>): void {
    this.store.dispatch(SprintActions.createSprint({ sprint }));
  }

  updateSprint(id: string, sprint: Partial<Sprint>): void {
    this.store.dispatch(SprintActions.updateSprint({ id, sprint }));
  }

  activateSprint(sprintId: string): void {
    this.store.dispatch(SprintActions.activateSprint({ sprintId }));
  }

  deleteSprint(sprintId: string): void {
    this.store.dispatch(SprintActions.deleteSprint({ sprintId }));
  }

  // Work Items
  createWorkItem(item: WorkItemRequest): void {
    this.store.dispatch(WorkItemActions.createWorkItem({ item }));
  }

  updateWorkItem(id: string, item: WorkItemRequest): void {
    this.store.dispatch(WorkItemActions.updateWorkItem({ id, item }));
  }

  deleteWorkItem(id: string): void {
    this.store.dispatch(WorkItemActions.deleteWorkItem({ id }));
  }

  advanceStage(id: string, targetStatus: string, pullRequest?: PullRequestLink): void {
    this.store.dispatch(WorkItemActions.advanceWorkItemStage({ id, targetStatus, pullRequest }));
  }

  updateQualityGates(id: string, gates: QualityGatesRequest): void {
    this.store.dispatch(WorkItemActions.updateQualityGates({ id, gates }));
  }

  // Team Members
  createTeamMember(member: Partial<TeamMember>): void {
    if (!member.teamId && this.currentTeam()?.id) {
      member.teamId = this.currentTeam()!.id;
    }
    this.store.dispatch(TeamMemberActions.createTeamMember({ member }));
  }

  updateTeamMember(member: TeamMember): void {
    this.store.dispatch(TeamMemberActions.updateTeamMember({ member }));
  }

  assignMemberSquad(memberId: string, teamId: string | null): Observable<TeamMember> {
    return this.http.put<TeamMember>(`${this.apiUrl}/teammembers/${memberId}/squad`, { teamId }).pipe(
      tap(() => this.store.dispatch(TeamMemberActions.loadTeamMembers()))
    );
  }

  deleteTeamMember(id: string): void {
    this.store.dispatch(TeamMemberActions.deleteTeamMember({ id }));
  }

  // Pull requests
  createPullRequestLog(request: PullRequestLogRequest): void {
    this.store.dispatch(PullRequestActions.createPullRequestLog({ request }));
  }

  deletePullRequestLog(id: string): void {
    this.store.dispatch(PullRequestActions.deletePullRequestLog({ id }));
  }

  // Blockers
  createBlocker(blocker: BlockerRequest): void {
    this.store.dispatch(BlockerActions.createBlocker({ blocker }));
  }

  updateBlocker(id: string, blocker: BlockerRequest): void {
    this.store.dispatch(BlockerActions.updateBlocker({ id, blocker }));
  }

  deleteBlocker(id: string): void {
    this.store.dispatch(BlockerActions.deleteBlocker({ id }));
  }

  resolveBlocker(id: string, notes?: string, blockedHours?: number): void {
    this.store.dispatch(BlockerActions.resolveBlocker({ id, notes, blockedHours }));
  }

  // Standup
  submitStandup(standup: StandupRequest): void {
    this.store.dispatch(StandupActions.submitStandup({ standup }));
  }

  updateStandup(id: string, standup: StandupRequest): void {
    this.store.dispatch(StandupActions.updateStandup({ id, standup }));
  }

  deleteStandup(id: string): void {
    this.store.dispatch(StandupActions.deleteStandup({ id }));
  }

  // Leaves
  submitLeave(leave: LeaveRequest): void {
    this.store.dispatch(LeaveActions.submitLeave({ leave }));
  }

  updateLeave(id: string, leave: LeaveRequest): void {
    this.store.dispatch(LeaveActions.updateLeave({ id, leave }));
  }

  addHolidays(request: HolidaysRequest): void {
    this.store.dispatch(LeaveActions.addHolidays({ request }));
  }

  deleteHoliday(id: string): void {
    this.store.dispatch(LeaveActions.deleteHoliday({ id }));
  }

  deleteLeave(id: string): void {
    this.store.dispatch(LeaveActions.deleteLeave({ id }));
  }

  // 1on1 Reviews
  submitFeedback(feedback: ReviewRequest): void {
    this.store.dispatch(ReviewActions.submitFeedback({ feedback }));
  }

  updateMonthlyFeedback(id: string, feedback: ReviewRequest): void {
    this.store.dispatch(ReviewActions.updateFeedback({ id, feedback }));
  }

  deleteMonthlyFeedback(id: string): void {
    this.store.dispatch(ReviewActions.deleteFeedback({ id }));
  }

  // Retrospectives
  createRetroCard(card: RetroCardRequest): void {
    this.store.dispatch(RetroActions.createRetroCard({ card }));
  }

  updateRetroCard(id: string, card: RetroCardRequest): void {
    this.store.dispatch(RetroActions.updateRetroCard({ id, card }));
  }

  deleteRetroCard(id: string): void {
    this.store.dispatch(RetroActions.deleteRetroCard({ id }));
  }

  voteRetroCard(id: string): void {
    this.store.dispatch(RetroActions.voteRetroCard({ id }));
  }

  createRetroAction(action: RetroActionRequest): void {
    this.store.dispatch(RetroActions.createRetroAction({ action }));
  }

  updateRetroAction(id: string, action: RetroActionRequest): void {
    this.store.dispatch(RetroActions.updateRetroAction({ id, action }));
  }

  deleteRetroAction(id: string): void {
    this.store.dispatch(RetroActions.deleteRetroAction({ id }));
  }

  toggleRetroAction(id: string): void {
    this.store.dispatch(RetroActions.toggleRetroAction({ id }));
  }

  // Kudos
  giveKudos(kudos: KudosRequest): void {
    this.store.dispatch(KudosActions.giveKudos({ kudos }));
  }

  addKudosReaction(id: string, reactionKey: string): void {
    this.store.dispatch(KudosActions.addKudosReaction({ id, reactionKey }));
  }

  // Tech Hub
  createTechDebt(item: TechDebtRequest): void {
    this.store.dispatch(TechHubActions.createTechDebt({ item }));
  }

  updateTechDebt(id: string, item: TechDebtRequest): void {
    this.store.dispatch(TechHubActions.updateTechDebt({ id, item }));
  }

  deleteTechDebt(id: string): void {
    this.store.dispatch(TechHubActions.deleteTechDebt({ id }));
  }

  resolveTechDebt(id: string, status: string = 'Resolved'): void {
    this.store.dispatch(TechHubActions.resolveTechDebt({ id, status }));
  }

  logTechTalk(log: TechTalkRequest): void {
    this.store.dispatch(TechHubActions.logTechTalk({ log }));
  }

  updateTechTalk(id: string, log: TechTalkRequest): void {
    this.store.dispatch(TechHubActions.updateTechTalk({ id, log }));
  }

  deleteTechTalk(id: string): void {
    this.store.dispatch(TechHubActions.deleteTechTalk({ id }));
  }

  // Preferences
  setCurrentRole(role: RoleType): void {
    rememberRole(role);
    this.store.dispatch(TeamMemberActions.setCurrentRole({ role }));
  }

  verifyAndUnlockSm(pin: string): Observable<boolean> {
    return this.http.post<{ success: boolean; message: string }>(`${this.apiUrl}/auth/verify-pin`, { pin }).pipe(
      map(response => {
        if (response && response.success) {
          this.isSmAuthenticated.set(true);
          this.setCurrentRole('ScrumMaster');
          return true;
        }
        return false;
      }),
      // 401 is a wrong PIN. Other errors are shown as they are.
      catchError((failure: ApiError) => (failure.status === 401 ? of(false) : throwError(() => failure)))
    );
  }

  lockSmSession(): void {
    this.isSmAuthenticated.set(false);
    this.setCurrentRole('Developer');
  }

  toggleDarkMode(): void {
    this.store.dispatch(TeamMemberActions.toggleDarkMode());
  }

  // Squads

  /**
   * Loads the squads and selects the one of the session.
   * @param known The session, when it has just been read.
   */
  loadTeams(known?: SessionState): void {
    // An older answer must not replace a newer one.
    this.teamsRequest?.unsubscribe();
    this.teamsRequest = this.http.get<Team[]>(`${this.apiUrl}/teams`).pipe(
      catchError(error => {
        console.error('[ScrumStateService] Failed to load teams from API:', error);
        return of([]);
      })
    ).subscribe({
      next: list => {
        this.teams.set(list);
        // The join code is only included for some roles, so take the new version.
        this.currentTeam.update(shown => list.find(team => team.id === shown?.id) ?? shown);
        const shownId = this.currentTeam()?.id;
        const savedId = readSquadId();
        this.restorePersistedRole();
        if (savedId === '' || list.length === 0) return;

        // The session decides, not what was on screen last.
        const session$ = known ? of(known) : this.memberSession.getSession().pipe(catchError(() => of(null)));
        session$.subscribe(session => {
          // The user has chosen another squad in the meantime.
          if (this.currentTeam()?.id !== shownId) return;

          const byId = (id: string | null | undefined) => list.find(team => team.id.toLowerCase() === id?.toLowerCase());
          const found = byId(session?.teamId) ?? (savedId ? byId(savedId) : list[0]);

          if (found && shownId !== found.id) {
            this.selectTeam(found, false);
          }
        });
      }
    });
  }

  selectTeam(team: Team | null, triggerReload: boolean = true): void {
    // Before anything of the new squad is shown, so that nothing is mixed.
    if (triggerReload && team?.id !== this.currentTeam()?.id) this.clearAllData();
    this.currentTeam.set(team);
    rememberSquadId(team?.id ?? null);
    if (triggerReload) {
      this.refreshAllData();
    }
  }

  /** Moves the session to another squad. Only a Scrum Master can do that, others need the join code. */
  switchTeam(team: Team): Observable<Team> {
    return this.memberSession.getSession().pipe(
      switchMap(session => {
        if (!session.isAuthenticated || session.teamId === team.id) return of(session);
        if (!PRIVILEGED_ROLES.includes(session.role)) return throwError(() => new Error(`Enter the join code of ${team.name} to open it.`));
        return this.http.put<SessionState>(`${this.apiUrl}/auth/squad/${team.id}`, {});
      }),
      map(() => {
        // The list may have been loaded again since the click.
        const current = this.teams().find(({ id }) => id === team.id) ?? team;
        this.selectTeam(current);
        return current;
      })
    );
  }

  createTeam(request: CreateTeamRequest): Observable<Team> {
    return this.http.post<Team>(`${this.apiUrl}/teams`, request).pipe(
      tap(team => this.teams.update(teamList => [...teamList, team])),
      switchMap(team => this.switchTeam(team))
    );
  }

  joinTeam(request: JoinTeamRequest): Observable<Team> {
    // The new session is an ordinary one, so Scrum Master access ends.
    return this.http.post<SessionState>(`${this.apiUrl}/auth/join`, request).pipe(
      tap(() => {
        this.sessionRequest?.unsubscribe();
        this.lockSmSession();
      }),
      // Empty until somebody has joined a squad.
      switchMap(session => this.http.get<Team[]>(`${this.apiUrl}/teams`).pipe(
        map(teams => {
          this.teams.set(teams);
          return teams.find(team => team.id === session.teamId)!;
        })
      )),
      map(team => {
        this.selectTeam(team);
        this.isSignedIn.set(true);
        return team;
      })
    );
  }

  changeJoinCode(teamId: string): Observable<Team> {
    return this.http.post<Team>(`${this.apiUrl}/teams/${teamId}/join-code`, {}).pipe(tap(team => this.replaceTeam(team)));
  }

  configureTeamQualityGates(teamId: string, dorCriteria: QualityGateCriterion[], dodCriteria: QualityGateCriterion[]): Observable<Team> {
    const payload: ConfigureTeamGatesRequest = { dorCriteria, dodCriteria };
    return this.http.put<Team>(`${this.apiUrl}/teams/${teamId}/quality-gates`, payload).pipe(tap(team => this.replaceTeam(team)));
  }

  private replaceTeam(changed: Team): void {
    this.teams.update(teams => teams.map(team => (team.id === changed.id ? changed : team)));
    if (this.currentTeam()?.id === changed.id) this.currentTeam.set(changed);
  }

  /** Restores the role after a reload, except Scrum Master, which needs the PIN. */
  private restorePersistedRole(): void {
    if (this.demoMode.isActive() && (readRole() ?? 'ScrumMaster') === 'ScrumMaster') {
      // A demo starts with that role, so that everything can be seen.
      this.isSmAuthenticated.set(true);
      this.setCurrentRole('ScrumMaster');
      return;
    }

    const role = readRole();
    if (role && role !== 'ScrumMaster' && role !== this.currentRole()) this.setCurrentRole(role);
  }
}
