import { Type } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { apiInterceptors } from '../core/interceptors/api-interceptors';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { Store, provideStore } from '@ngrx/store';
import {
  BlockerActions,
  KudosActions,
  LeaveActions,
  PullRequestActions,
  RetroActions,
  ReviewActions,
  SprintActions,
  StandupActions,
  TeamMemberActions,
  TechHubActions,
  WorkItemActions,
  appReducers
} from '../core/state';
import { NotificationService } from '../core/services/notification.service';
import { ScrumStateService } from '../core/services/scrum-state.service';
import { savesSucceed } from './saves-succeed.spec';

type Rows = Record<string, unknown>[];

export interface SquadData {
  sprints?: Rows;
  members?: Rows;
  workItems?: Rows;
  blockers?: Rows;
  standups?: Rows;
  leaves?: Rows;
  holidays?: Rows;
  reviews?: Rows;
  cards?: Rows;
  actions?: Rows;
  kudos?: Rows;
  techDebt?: Rows;
  techTalks?: Rows;
  pullRequests?: Rows;
}

/** The real state service over a real store, with no effects, so a test decides what is loaded. Dialogs see every save succeed. */
export class SquadHarness {
  readonly state: ScrumStateService;
  readonly http: HttpTestingController;
  readonly success: jasmine.Spy;
  readonly error: jasmine.Spy;
  private readonly store: Store;

  constructor() {
    localStorage.clear();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withInterceptors(apiInterceptors)), provideHttpClientTesting(), provideRouter([]), provideStore(appReducers)]
    });
    this.state = TestBed.inject(ScrumStateService);
    this.http = TestBed.inject(HttpTestingController);
    this.store = TestBed.inject(Store);
    this.http.match('/api/teams').forEach(request => request.flush([]));
    this.success = spyOn(TestBed.inject(NotificationService), 'showSuccess');
    this.error = spyOn(TestBed.inject(NotificationService), 'showError');
    savesSucceed();
  }

  load(data: SquadData): this {
    const rows = (value: Rows) => value as never;
    if (data.sprints) this.store.dispatch(SprintActions.loadSprintsSuccess({ sprints: rows(data.sprints) }));
    if (data.members) this.store.dispatch(TeamMemberActions.loadTeamMembersSuccess({ members: rows(data.members) }));
    if (data.workItems) this.store.dispatch(WorkItemActions.loadWorkItemsSuccess({ items: rows(data.workItems) }));
    if (data.blockers) this.store.dispatch(BlockerActions.loadBlockersSuccess({ blockers: rows(data.blockers) }));
    if (data.standups) this.store.dispatch(StandupActions.loadStandupsSuccess({ standups: rows(data.standups) }));
    if (data.leaves) this.store.dispatch(LeaveActions.loadLeavesSuccess({ leaves: rows(data.leaves) }));
    if (data.holidays) this.store.dispatch(LeaveActions.loadHolidaysSuccess({ holidays: rows(data.holidays) }));
    if (data.reviews) this.store.dispatch(ReviewActions.loadFeedbacksSuccess({ feedbacks: rows(data.reviews) }));
    if (data.cards || data.actions) this.store.dispatch(RetroActions.loadRetrosSuccess({ cards: rows(data.cards ?? []), actions: rows(data.actions ?? []) }));
    if (data.kudos) this.store.dispatch(KudosActions.loadKudosSuccess({ kudos: rows(data.kudos) }));
    if (data.techDebt || data.techTalks) this.store.dispatch(TechHubActions.loadTechHubSuccess({ techDebt: rows(data.techDebt ?? []), techTalks: rows(data.techTalks ?? []) }));
    if (data.pullRequests) this.store.dispatch(PullRequestActions.loadPullRequestsSuccess({ prLogs: rows(data.pullRequests) }));
    return this;
  }

  inSquad(id: string, name = 'Squad'): this {
    this.state.teams.set([{ id, name }] as never);
    this.state.currentTeam.set({ id, name } as never);
    return this;
  }

  asScrumMaster(): this {
    this.state.isSmAuthenticated.set(true);
    this.state.setCurrentRole('ScrumMaster');
    return this;
  }

  render<T>(type: Type<T>, inputs: Record<string, unknown> = {}): { fixture: ComponentFixture<T>; component: T } {
    const fixture = TestBed.createComponent(type);
    for (const [name, value] of Object.entries(inputs)) fixture.componentRef.setInput(name, value);
    fixture.detectChanges();
    return { fixture, component: fixture.componentInstance };
  }
}
