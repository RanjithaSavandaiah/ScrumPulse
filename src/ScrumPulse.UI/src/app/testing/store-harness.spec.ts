import { TestBed } from '@angular/core/testing';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, TestRequest, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideEffects } from '@ngrx/effects';
import { provideStore } from '@ngrx/store';
import { apiInterceptors } from '../core/interceptors/api-interceptors';
import { ScrumStateService } from '../core/services/scrum-state.service';
import { appEffects, appReducers } from '../core/state';

/** What each list endpoint returns when the application starts. */
export const LISTS: Record<string, object[]> = {
  '/api/sprints': [{ id: 's1', name: 'One', isActive: true }, { id: 's2', name: 'Two', isActive: false }],
  '/api/teammembers?all=true': [{ id: 'm1', name: 'Anna' }],
  '/api/workitems': [{ id: 'w1', title: 'Login', sprintId: 's1' }, { id: 'w2', title: 'Other', sprintId: 's2' }],
  '/api/blockers': [{ id: 'b1', title: 'VPN' }, { id: 'b2', title: 'Other' }],
  '/api/standups': [{ id: 'd1', todayPlan: 'Test' }, { id: 'd2', todayPlan: 'Other' }],
  '/api/leaves': [{ id: 'l1', reason: 'Holiday' }, { id: 'l2', reason: 'Other' }],
  '/api/holidays': [{ id: 'h1', date: '2027-01-26', name: 'Republic Day', location: 'Pune' }, { id: 'h2', date: '2027-05-01', name: 'Labour Day', location: '' }],
  '/api/retrospectives/cards': [{ id: 'c1', content: 'Good' }, { id: 'c2', content: 'Other', upvotesCount: 4 }],
  '/api/retrospectives/actions': [{ id: 'a1', title: 'Act' }, { id: 'a2', title: 'Other' }],
  '/api/kudos': [{ id: 'k1', message: 'Thanks' }, { id: 'k2', message: 'Other', reactionEmojis: { star: 2 } }],
  '/api/techhub/tech-debt': [{ id: 't1', title: 'Old lib' }, { id: 't2', title: 'Other' }],
  '/api/techhub/tech-talks': [{ id: 'x1', topic: 'Signals' }, { id: 'x2', topic: 'Other' }],
  '/api/pullrequests': [{ id: 'p1', prTitle: 'Fix' }, { id: 'p2', prTitle: 'Other' }],
  '/api/pullrequests/developer-metrics': [{ developerId: 'm1' }]
};

/** The real store, effects and reducers, with every list loaded, so a test covers a change from the click to the list. */
export class StoreHarness {
  readonly service: ScrumStateService;
  readonly http: HttpTestingController;

  constructor() {
    localStorage.clear();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withInterceptors(apiInterceptors)), provideHttpClientTesting(), provideStore(appReducers), provideEffects(appEffects)]
    });
    this.service = TestBed.inject(ScrumStateService);
    this.http = TestBed.inject(HttpTestingController);
    this.service.loadTeams();
    this.service.refreshAllData();
    this.http.match('/api/teams').forEach(request => request.flush([]));
    this.answerAll(request => request.flush(LISTS[request.request.urlWithParams]));
  }

  answerAll(respond: (request: TestRequest) => void): void {
    this.http.match(request => !request.url.endsWith('/api/teams')).filter(request => !request.cancelled).forEach(respond);
  }

  finish(): void {
    this.http.verify();
    localStorage.clear();
  }
}
