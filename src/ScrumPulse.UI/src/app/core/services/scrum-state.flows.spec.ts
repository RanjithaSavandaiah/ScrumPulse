import { TestBed } from '@angular/core/testing';
import { HttpTestingController } from '@angular/common/http/testing';
import { Observable } from 'rxjs';
import { DemoModeService } from '../../demo/demo-mode.service';
import { ApiError } from '../interceptors/error.interceptor';
import { InsightsService } from './insights.service';
import { MemberSessionService } from './member-session.service';
import { NotificationService } from './notification.service';
import { PullRequestImportService } from './pull-request-import.service';
import { ReportExportService } from './report-export.service';
import { ScrumStateService } from './scrum-state.service';
import { DEMO } from '../../testing/demo-session.spec';
import { LISTS, StoreHarness } from '../../testing/store-harness.spec';

describe('Saving and loading through the store', () => {
  let store: StoreHarness;
  let service: ScrumStateService;
  let insights: InsightsService;
  let memberSession: MemberSessionService;
  let http: HttpTestingController;

  beforeEach(() => {
    store = new StoreHarness();
    ({ service, http } = store);
    insights = TestBed.inject(InsightsService);
    memberSession = TestBed.inject(MemberSessionService);
  });

  afterEach(() => store.finish());

  const ids = (list: readonly { id: string }[]) => list.map(item => item.id);

  it('fills every list when the application starts', () => {
    expect(ids(service.sprints())).toEqual(['s1', 's2']);
    expect(service.activeSprint()?.id).toBe('s1');
    expect(ids(service.members())).toEqual(['m1']);
    expect(ids(service.workItems())).toEqual(['w1', 'w2']);
    expect(ids(service.blockers())).toEqual(['b1', 'b2']);
    expect(ids(service.standups())).toEqual(['d1', 'd2']);
    expect(ids(service.leaves())).toEqual(['l1', 'l2']);
    expect(ids(service.retroCards())).toEqual(['c1', 'c2']);
    expect(ids(service.retroActions())).toEqual(['a1', 'a2']);
    expect(ids(service.kudos())).toEqual(['k1', 'k2']);
    expect(ids(service.techDebt())).toEqual(['t1', 't2']);
    expect(ids(service.techTalks())).toEqual(['x1', 'x2']);
    expect(ids(service.prLogs())).toEqual(['p1', 'p2']);
    expect(service.developerPrMetrics().length).toBe(1);
  });

  interface Change {
    name: string;
    run: () => void;
    method: string;
    url: string;
    reply: object | null;
    list: () => readonly { id: string }[];
    expected: string[];
    /** Checked on the first item when the change is an update. */
    field?: string;
    /** The card itself shows the change, so there is no message. */
    silent?: boolean;
  }

  const changes: Change[] = [
    { name: 'create work item', run: () => service.createWorkItem({} as never), method: 'POST', url: '/api/workitems', reply: { id: 'new' }, list: () => service.workItems(), expected: ['new', 'w1', 'w2'] },
    { name: 'update work item', run: () => service.updateWorkItem('w1', {} as never), method: 'PUT', url: '/api/workitems/w1', reply: { id: 'w1', title: 'changed' }, list: () => service.workItems(), expected: ['w1', 'w2'], field: 'title' },
    { name: 'advance work item', run: () => service.advanceStage('w1', 'Done'), method: 'POST', url: '/api/workitems/w1/advance-stage', reply: { id: 'w1', status: 'changed' }, list: () => service.workItems(), expected: ['w1', 'w2'], field: 'status', silent: true },
    { name: 'check quality gates', run: () => service.updateQualityGates('w1', {} as never), method: 'POST', url: '/api/workitems/w1/quality-gates', reply: { id: 'w1', title: 'changed' }, list: () => service.workItems(), expected: ['w1', 'w2'], field: 'title' },
    { name: 'delete work item', run: () => service.deleteWorkItem('w1'), method: 'DELETE', url: '/api/workitems/w1', reply: null, list: () => service.workItems(), expected: ['w2'] },
    { name: 'add member', run: () => service.createTeamMember({}), method: 'POST', url: '/api/teammembers', reply: { id: 'new' }, list: () => service.members(), expected: ['m1', 'new'] },
    { name: 'update member', run: () => service.updateTeamMember({ id: 'm1' } as never), method: 'PUT', url: '/api/teammembers/m1', reply: { id: 'm1', location: 'changed' }, list: () => service.members(), expected: ['m1'], field: 'location' },
    { name: 'remove member', run: () => service.deleteTeamMember('m1'), method: 'DELETE', url: '/api/teammembers/m1', reply: null, list: () => service.members(), expected: [] },
    { name: 'raise blocker', run: () => service.createBlocker({} as never), method: 'POST', url: '/api/blockers', reply: { id: 'new' }, list: () => service.blockers(), expected: ['new', 'b1', 'b2'] },
    { name: 'update blocker', run: () => service.updateBlocker('b1', {} as never), method: 'PUT', url: '/api/blockers/b1', reply: { id: 'b1', title: 'changed' }, list: () => service.blockers(), expected: ['b1', 'b2'], field: 'title' },
    { name: 'resolve blocker', run: () => service.resolveBlocker('b1'), method: 'POST', url: '/api/blockers/b1/resolve', reply: { id: 'b1', resolutionNotes: 'changed' }, list: () => service.blockers(), expected: ['b1', 'b2'], field: 'resolutionNotes' },
    { name: 'delete blocker', run: () => service.deleteBlocker('b1'), method: 'DELETE', url: '/api/blockers/b1', reply: null, list: () => service.blockers(), expected: ['b2'] },
    { name: 'submit standup', run: () => service.submitStandup({} as never), method: 'POST', url: '/api/standups', reply: { id: 'new' }, list: () => service.standups(), expected: ['new', 'd1', 'd2'] },
    { name: 'update standup', run: () => service.updateStandup('d1', {} as never), method: 'PUT', url: '/api/standups/d1', reply: { id: 'd1', todayPlan: 'changed' }, list: () => service.standups(), expected: ['d1', 'd2'], field: 'todayPlan' },
    { name: 'delete standup', run: () => service.deleteStandup('d1'), method: 'DELETE', url: '/api/standups/d1', reply: null, list: () => service.standups(), expected: ['d2'] },
    { name: 'book leave', run: () => service.submitLeave({} as never), method: 'POST', url: '/api/leaves', reply: { id: 'new' }, list: () => service.leaves(), expected: ['new', 'l1', 'l2'] },
    { name: 'update leave', run: () => service.updateLeave('l1', {} as never), method: 'PUT', url: '/api/leaves/l1', reply: { id: 'l1', reason: 'changed' }, list: () => service.leaves(), expected: ['l1', 'l2'], field: 'reason' },
    { name: 'delete leave', run: () => service.deleteLeave('l1'), method: 'DELETE', url: '/api/leaves/l1', reply: null, list: () => service.leaves(), expected: ['l2'] },
    { name: 'add a holiday', run: () => service.addHolidays({} as never), method: 'POST', url: '/api/holidays', reply: [{ id: 'new', date: '2027-03-01', location: '' }], list: () => service.holidays(), expected: ['h1', 'new', 'h2'] },
    { name: 'rename a holiday', run: () => service.addHolidays({} as never), method: 'POST', url: '/api/holidays', reply: [{ id: 'h1', date: '2027-01-26', location: 'Pune', name: 'changed' }], list: () => service.holidays(), expected: ['h1', 'h2'], field: 'name' },
    { name: 'delete holiday', run: () => service.deleteHoliday('h1'), method: 'DELETE', url: '/api/holidays/h1', reply: null, list: () => service.holidays(), expected: ['h2'] },
    { name: 'add review', run: () => service.submitFeedback({} as never), method: 'POST', url: '/api/feedback', reply: { id: 'new' }, list: () => service.monthlyFeedbacks(), expected: ['new'] },
    { name: 'add retro card', run: () => service.createRetroCard({} as never), method: 'POST', url: '/api/retrospectives/cards', reply: { id: 'new' }, list: () => service.retroCards(), expected: ['new', 'c1', 'c2'] },
    { name: 'update retro card', run: () => service.updateRetroCard('c1', {} as never), method: 'PUT', url: '/api/retrospectives/cards/c1', reply: { id: 'c1', content: 'changed' }, list: () => service.retroCards(), expected: ['c1', 'c2'], field: 'content' },
    { name: 'delete retro card', run: () => service.deleteRetroCard('c1'), method: 'DELETE', url: '/api/retrospectives/cards/c1', reply: null, list: () => service.retroCards(), expected: ['c2'] },
    { name: 'add retro action', run: () => service.createRetroAction({} as never), method: 'POST', url: '/api/retrospectives/actions', reply: { id: 'new' }, list: () => service.retroActions(), expected: ['new', 'a1', 'a2'] },
    { name: 'update retro action', run: () => service.updateRetroAction('a1', {} as never), method: 'PUT', url: '/api/retrospectives/actions/a1', reply: { id: 'a1', title: 'changed' }, list: () => service.retroActions(), expected: ['a1', 'a2'], field: 'title' },
    { name: 'toggle retro action', run: () => service.toggleRetroAction('a1'), method: 'POST', url: '/api/retrospectives/actions/a1/toggle', reply: { id: 'a1', title: 'changed' }, list: () => service.retroActions(), expected: ['a1', 'a2'], field: 'title', silent: true },
    { name: 'delete retro action', run: () => service.deleteRetroAction('a1'), method: 'DELETE', url: '/api/retrospectives/actions/a1', reply: null, list: () => service.retroActions(), expected: ['a2'] },
    { name: 'give kudos', run: () => service.giveKudos({} as never), method: 'POST', url: '/api/kudos', reply: { id: 'new' }, list: () => service.kudos(), expected: ['new', 'k1', 'k2'] },
    { name: 'log tech debt', run: () => service.createTechDebt({} as never), method: 'POST', url: '/api/techhub/tech-debt', reply: { id: 'new' }, list: () => service.techDebt(), expected: ['new', 't1', 't2'] },
    { name: 'update tech debt', run: () => service.updateTechDebt('t1', {} as never), method: 'PUT', url: '/api/techhub/tech-debt/t1', reply: { id: 't1', title: 'changed' }, list: () => service.techDebt(), expected: ['t1', 't2'], field: 'title' },
    { name: 'resolve tech debt', run: () => service.resolveTechDebt('t1'), method: 'POST', url: '/api/techhub/tech-debt/t1/resolve', reply: { id: 't1', status: 'changed' }, list: () => service.techDebt(), expected: ['t1', 't2'], field: 'status' },
    { name: 'delete tech debt', run: () => service.deleteTechDebt('t1'), method: 'DELETE', url: '/api/techhub/tech-debt/t1', reply: null, list: () => service.techDebt(), expected: ['t2'] },
    { name: 'log tech talk', run: () => service.logTechTalk({} as never), method: 'POST', url: '/api/techhub/tech-talks', reply: { id: 'new' }, list: () => service.techTalks(), expected: ['new', 'x1', 'x2'] },
    { name: 'update tech talk', run: () => service.updateTechTalk('x1', {} as never), method: 'PUT', url: '/api/techhub/tech-talks/x1', reply: { id: 'x1', topic: 'changed' }, list: () => service.techTalks(), expected: ['x1', 'x2'], field: 'topic' },
    { name: 'delete tech talk', run: () => service.deleteTechTalk('x1'), method: 'DELETE', url: '/api/techhub/tech-talks/x1', reply: null, list: () => service.techTalks(), expected: ['x2'] },
    { name: 'log pull request', run: () => service.createPullRequestLog({} as never), method: 'POST', url: '/api/pullrequests', reply: { id: 'new' }, list: () => service.prLogs(), expected: ['new', 'p1', 'p2'] },
    { name: 'delete pull request', run: () => service.deletePullRequestLog('p1'), method: 'DELETE', url: '/api/pullrequests/p1', reply: null, list: () => service.prLogs(), expected: ['p2'] },
    { name: 'add sprint', run: () => service.createSprint({}), method: 'POST', url: '/api/sprints', reply: { id: 'new', name: 'New' }, list: () => service.sprints(), expected: ['new', 's1', 's2'] },
    { name: 'update sprint', run: () => service.updateSprint('s1', {}), method: 'PUT', url: '/api/sprints/s1', reply: { id: 's1', name: 'changed' }, list: () => service.sprints(), expected: ['s1', 's2'], field: 'name' },
    { name: 'delete sprint', run: () => service.deleteSprint('s2'), method: 'DELETE', url: '/api/sprints/s2', reply: null, list: () => service.sprints(), expected: ['s1'] }
  ];

  for (const change of changes) {
    it(`${change.name}: shows the saved result`, () => {
      const confirmed = spyOn(TestBed.inject(NotificationService), 'showSuccess');
      change.run();
      const request = http.expectOne({ method: change.method, url: change.url });
      expect(confirmed).not.toHaveBeenCalled();
      request.flush(change.reply);
      // Some changes also count the leave again.
      http.match({ method: 'GET', url: '/api/leaves' });
      expect(confirmed).toHaveBeenCalledTimes(change.silent ? 0 : 1);

      expect(ids(change.list())).toEqual(change.expected);
      if (change.field) {
        expect((change.list()[0] as unknown as Record<string, unknown>)[change.field]).toBe('changed');
      }
    });

    it(`${change.name}: leaves the list alone when saving fails`, () => {
      spyOn(console, 'error');
      const notification = TestBed.inject(NotificationService);
      const confirmed = spyOn(notification, 'showSuccess');
      const refused = spyOn(notification, 'showError');
      const before = ids(change.list());

      change.run();
      http.expectOne({ method: change.method, url: change.url }).flush({ message: 'Not allowed today' }, { status: 400, statusText: 'Bad Request' });

      expect(ids(change.list())).toEqual(before);
      expect(confirmed).not.toHaveBeenCalled();
      expect(refused).toHaveBeenCalledOnceWith(jasmine.any(String), 'Not allowed today', 'alert-triangle');
    });
  }

  it('counts leave again when holidays or the location of a person change', () => {
    const loads = () => http.match('/api/leaves').length;
    service.deleteHoliday('h1');
    http.expectOne('/api/holidays/h1').flush(null);
    expect(loads()).toBe(1);
    service.updateTeamMember({ id: 'm1' } as never);
    http.expectOne('/api/teammembers/m1').flush({ id: 'm1', location: 'Pune' });
    expect(loads()).toBe(1);
  });

  it('counts a vote at once, then takes the number the server reports', () => {
    spyOn(console, 'error');
    service.voteRetroCard('c1');
    expect(service.retroCards().map(card => card.upvotesCount)).toEqual([1, 4]);
    http.expectOne('/api/retrospectives/cards/c1/vote').flush({ id: 'c1', upvotesCount: 7 });
    expect(service.retroCards()[0].upvotesCount).toBe(7);

    service.voteRetroCard('c2');
    expect(service.retroCards()[1].upvotesCount).toBe(5);
    http.expectOne('/api/retrospectives/cards/c2/vote').flush('no', { status: 500, statusText: 'Server Error' });
    store.answerAll(request => request.flush(LISTS[request.request.urlWithParams]));
    expect(service.retroCards()[1].upvotesCount).toBe(4);
  });

  it('counts a reaction at once, then takes the number the server reports', () => {
    spyOn(console, 'error');
    service.addKudosReaction('k1', 'star');
    service.addKudosReaction('k2', 'star');
    expect(service.kudos().map(card => card.reactionEmojis?.['star'])).toEqual([1, 3]);

    http.expectOne('/api/kudos/k1/react').flush({ id: 'k1', reactionEmojis: { star: 9 } });
    expect(service.kudos().map(card => card.reactionEmojis?.['star'])).toEqual([9, 3]);
    http.expectOne('/api/kudos/k2/react').flush('no', { status: 500, statusText: 'Server Error' });
    store.answerAll(request => request.flush(LISTS[request.request.urlWithParams]));
    expect(service.kudos().map(card => card.reactionEmojis?.['star'])).toEqual([undefined, 2] as never);
  });

  it('names the person in the confirmation, when the person is known', () => {
    const confirmed = spyOn(TestBed.inject(NotificationService), 'showSuccess');
    for (const [teamMemberId, name] of [['m1', 'Anna'], ['gone', 'team member']]) {
      service.submitStandup({} as never);
      http.expectOne('/api/standups').flush({ id: 'new', teamMemberId });
      expect(confirmed.calls.mostRecent().args[1]).toBe(`Daily standup for ${name} was added.`);
    }
  });

  it('sends the pull request with the stage, and ignores a second click while saving', () => {
    service.advanceStage('w1', 'PrCreated', { prNumber: '#7', prUrl: 'https://example.com/pull/7' });
    service.advanceStage('w1', 'PrCreated', { prNumber: '#7', prUrl: 'https://example.com/pull/7' });
    service.advanceStage('w2', 'Done');

    const first = http.expectOne('/api/workitems/w1/advance-stage');
    expect(first.request.body).toEqual({ targetStatus: 'PrCreated', prNumber: '#7', prUrl: 'https://example.com/pull/7' });
    first.flush({ id: 'w1', status: 'PrCreated' });
    http.expectOne('/api/workitems/w2/advance-stage').flush({ id: 'w2', status: 'Done' });

    service.advanceStage('w1', 'PrApproved');
    http.expectOne('/api/workitems/w1/advance-stage').flush({ id: 'w1', status: 'PrApproved' });
    expect(service.workItems().map(item => item.status)).toEqual(['PrApproved', 'Done']);
  });

  it('changes and removes a one to one review', () => {
    spyOn(console, 'error');
    service.submitFeedback({} as never);
    http.expectOne('/api/feedback').flush({ id: 'f1' });
    service.submitFeedback({} as never);
    http.expectOne('/api/feedback').flush({ id: 'f2' });

    service.updateMonthlyFeedback('f1', {} as never);
    http.expectOne('/api/feedback/f1').flush({ id: 'f1', monthYear: '2026-01' });
    expect(service.monthlyFeedbacks().map(review => review.monthYear)).toEqual([undefined as unknown as string, '2026-01']);

    service.updateMonthlyFeedback('f1', {} as never);
    http.expectOne('/api/feedback/f1').flush('no', { status: 500, statusText: 'Server Error' });
    service.deleteMonthlyFeedback('f2');
    http.expectOne('/api/feedback/f2').flush('no', { status: 500, statusText: 'Server Error' });
    expect(ids(service.monthlyFeedbacks())).toEqual(['f2', 'f1']);

    service.deleteMonthlyFeedback('f2');
    http.expectOne('/api/feedback/f2').flush(null);
    expect(ids(service.monthlyFeedbacks())).toEqual(['f1']);
  });

  it('keeps one active sprint, whichever way it changes', () => {
    service.activateSprint('s2');
    http.expectOne('/api/sprints/s2/activate').flush({ id: 's2', name: 'Two', isActive: true });
    expect(service.sprints().map(sprint => sprint.isActive)).toEqual([false, true]);
    expect(service.activeSprint()?.id).toBe('s2');

    service.updateSprint('s2', {});
    http.expectOne('/api/sprints/s2').flush({ id: 's2', name: 'Renamed', isActive: true });
    expect(service.activeSprint()?.name).toBe('Renamed');

    service.createSprint({});
    http.expectOne('/api/sprints').flush({ id: 's3', name: 'Three', isActive: true });
    expect(service.sprints().filter(sprint => sprint.isActive).map(sprint => sprint.id)).toEqual(['s3']);

    for (const [id, next] of [['s3', 's1'], ['s1', 's2'], ['s2', undefined]] as const) {
      service.deleteSprint(id);
      http.expectOne(`/api/sprints/${id}`).flush(null);
      expect(service.activeSprint()?.id).toBe(next);
    }
    expect(service.workItems().map(item => item.sprintId)).toEqual([undefined, undefined]);
  });

  it('explains a rejected change in the words of the server', () => {
    spyOn(console, 'error');
    const showError = spyOn(TestBed.inject(NotificationService), 'showError');
    const reject = (run: () => void, url: string, body: object | null) => {
      run();
      http.expectOne(url).flush(body, { status: 400, statusText: 'Bad Request' });
      return showError.calls.mostRecent().args[1];
    };
    const validation = { title: 'One or more validation errors occurred.', errors: { Name: ['Too short'], Goal: ['Too long'] } };

    for (const [run, url] of [
      [() => service.createSprint({}), '/api/sprints'],
      [() => service.updateSprint('s1', {}), '/api/sprints/s1'],
      [() => service.createTeamMember({}), '/api/teammembers'],
      [() => service.createBlocker({} as never), '/api/blockers'],
      [() => service.updateBlocker('b1', {} as never), '/api/blockers/b1']
    ] as const) {
      expect(reject(run, url, { detail: 'Dates overlap' })).toBe('Dates overlap');
      expect(reject(run, url, { title: 'Invalid range' })).toBe('Invalid range');
      expect(reject(run, url, validation)).toBe('Too short, Too long');
      expect(reject(run, url, null)).toContain('400');
    }

    for (const [run, url] of [
      [() => service.activateSprint('s1'), '/api/sprints/s1/activate'],
      [() => service.deleteSprint('s1'), '/api/sprints/s1'],
      [() => service.deleteTeamMember('m1'), '/api/teammembers/m1']
    ] as const) {
      expect(reject(run, url, { detail: 'In use' })).toBe('In use');
      expect(reject(run, url, { title: 'Conflict' })).toBe('Conflict');
      expect(reject(run, url, null)).toContain('400');
    }

    for (const [run, url] of [
      [() => service.createWorkItem({} as never), '/api/workitems'],
      [() => service.updateWorkItem('w1', {} as never), '/api/workitems/w1']
    ] as const) {
      expect(reject(run, url, { message: 'Title is mandatory' })).toBe('Title is mandatory');
      expect(reject(run, url, null)).toContain('400');
    }
  });

  it('starts empty when nothing can be loaded', () => {
    spyOn(console, 'error');
    service.clearAllData();
    service.refreshAllData();
    store.answerAll(request => request.flush('no', { status: 503, statusText: 'Unavailable' }));

    for (const list of [service.sprints(), service.members(), service.workItems(), service.blockers(), service.standups(), service.leaves(), service.retroCards(), service.retroActions(), service.kudos(), service.techDebt(), service.techTalks(), service.prLogs(), service.developerPrMetrics()]) {
      expect(list as readonly unknown[]).toEqual([]);
    }
    expect(service.activeSprint()).toBeNull();
  });

  it('loads the capacity of a sprint, and clears it without one', () => {
    spyOn(console, 'error');
    service.loadSprintCapacity('s1');
    http.expectOne('/api/leaves/capacity/s1').flush({ sprintId: 's1' });
    expect(service.capacity()?.sprintId).toBe('s1');

    service.loadSprintCapacity('s1');
    http.expectOne('/api/leaves/capacity/s1').flush('no', { status: 500, statusText: 'Server Error' });
    expect(service.capacity()?.sprintId).toBe('s1');

    service.loadSprintCapacity(undefined);
    expect(service.capacity()).toBeNull();
  });

  it('asks for nothing but the session when nobody is signed in', () => {
    service.isSmAuthenticated.set(true);
    service.loadSquad();
    http.expectOne('/api/auth/session').flush({ isAuthenticated: false });
    TestBed.tick();

    http.verify();
    expect([service.isSignedIn(), service.isSmAuthenticated(), service.currentTeam()]).toEqual([false, false, null]);
    expect([service.workItems().length, service.members().length, service.teams().length]).toEqual([0, 0, 0]);
  });

  it('is signed in after joining, even when an earlier answer says otherwise', () => {
    service.loadSquad();
    const early = http.expectOne('/api/auth/session');
    service.joinTeam({ joinCode: 'CODE' } as never).subscribe();
    http.expectOne('/api/auth/join').flush({ teamId: 'B' });
    http.expectOne('/api/teams').flush([{ id: 'B' }]);
    store.answerAll(request => request.flush([]));

    expect([early.cancelled, service.isSignedIn(), service.currentTeam()?.id]).toEqual([true, true, 'B']);
  });

  it('tries to load when the session cannot be read, so the screens say what is wrong', () => {
    spyOn(console, 'error');
    service.loadSquad();
    http.expectOne('/api/auth/session').flush(null, { status: 503, statusText: 'Unavailable' });
    http.expectOne('/api/teams').flush([]);

    expect(service.isSignedIn()).toBeTrue();
    store.answerAll(request => request.flush([]));
  });

  it('swaps the squad for the sample squads in the demo, and back', () => {
    const demo = TestBed.inject(DemoModeService);
    const answer = (session: object, teams: object[], member: string) => {
      TestBed.tick();
      http.expectOne('/api/auth/session').flush(session);
      http.expectOne('/api/teams').flush(teams);
      TestBed.tick();
      http.match('/api/feedback').forEach(request => request.flush([]));
      store.answerAll(request => request.flush(request.request.url.includes('teammembers') ? [{ id: member }] : []));
    };

    demo.open(DEMO);
    answer({ isAuthenticated: true, teamId: 'sample', role: 'ScrumMaster' }, [{ id: 'sample', name: 'Checkout Squad' }], 'sample-member');
    expect([service.currentTeam()?.id, service.isScrumMaster(), ids(service.members())]).toEqual(['sample', true, ['sample-member']]);

    demo.end();
    http.expectOne('/api/demo').flush(null);
    answer({ isAuthenticated: true, teamId: 'A', role: 'Developer' }, [{ id: 'A' }], 'm1');
    expect([service.currentTeam()?.id, service.isScrumMaster(), ids(service.members())]).toEqual(['A', false, ['m1']]);
  });

  it('summarises delivery, waiting time and blockers for the executive page', () => {
    expect(service.executiveReport()).toEqual(jasmine.objectContaining({ sprintName: 'One', sayDoRatioPercentage: 0, blockerCapacityImpactSummary: jasmine.stringContaining('No hours were lost') }));

    service.updateWorkItem('w1', {} as never);
    http.expectOne('/api/workitems/w1').flush({ id: 'w1', status: 'Done', storyPoints: 6, type: 'Bug', isEscapedDefect: true, pickupLatencyHours: 2, devCycleTimeHours: 10 });
    service.updateWorkItem('w2', {} as never);
    http.expectOne('/api/workitems/w2').flush({ id: 'w2', status: 'InProgress', storyPoints: 3, pickupLatencyHours: 5 });
    service.updateBlocker('b1', {} as never);
    http.expectOne('/api/blockers/b1').flush({ id: 'b1', sprintId: 's1', isResolved: true, hoursWaiting: 4, blockedHours: 16 });
    service.updateSprint('s1', {});
    http.expectOne('/api/sprints/s1').flush({ id: 's1', name: 'One', isActive: true, committedStoryPoints: 12 });

    service.updateSprint('s2', {});
    http.expectOne('/api/sprints/s2').flush({ id: 's2', name: 'Renamed' });
    expect(service.activeSprint()?.id).toBe('s1');

    expect(service.executiveReport()).toEqual(jasmine.objectContaining({
      deliveredPoints: 6, inFlightPoints: 3, sayDoRatioPercentage: 50, avgPickupLatencyHours: 3.5, avgDevTimeHours: 10, avgPrReviewHours: 0,
      escapedDefectsCount: 1, inSprintBugsCount: 1, avgBlockerResolutionHours: 4, totalBlockedHours: 16, lostStoryPointsCapacity: 2
    }));

    for (const id of ['s1', 's2']) {
      service.deleteSprint(id);
      http.expectOne(`/api/sprints/${id}`).flush(null);
    }
    expect(service.executiveReport()).toEqual(jasmine.objectContaining({ sprintId: 'all', totalBlockedHours: 16, sayDoRatioPercentage: 0 }));
  });

  it('starts without squads or a remembered role when neither can be read', () => {
    spyOn(console, 'error');
    const warn = spyOn(console, 'warn');
    service.loadTeams();
    http.expectOne('/api/teams').flush(null, { status: 503, statusText: 'Unavailable' });
    expect(service.teams()).toEqual([]);

    spyOn(Storage.prototype, 'getItem').and.callFake(key => {
      if (key === 'scrumpulse_current_role') throw new Error('blocked');
      return null;
    });
    service.loadTeams();
    http.expectOne('/api/teams').flush([]);
    expect(warn).toHaveBeenCalledTimes(1);
    expect(service.currentRole()).toBe('Developer');
  });

  it('suggests a person with the current role, or anybody', () => {
    expect(service.currentMember()?.id).toBe('m1');
    service.createTeamMember({});
    http.expectOne('/api/teammembers').flush({ id: 'm2', name: 'Bob', role: 'Developer' });
    expect(service.currentMember()?.id).toBe('m2');
    service.clearAllData();
    expect(service.currentMember()).toBeNull();
  });

  it('refreshes pull requests after a sync or an import', () => {
    const refreshed = () => ['/api/pullrequests', '/api/pullrequests/developer-metrics'].forEach(url => http.expectOne(url).flush([]));

    TestBed.inject(PullRequestImportService).sync().subscribe();
    http.expectOne('/api/pullrequests/sync').flush({});
    refreshed();

    TestBed.inject(PullRequestImportService).importCsv(new File(['PR'], 'prs.csv')).subscribe();
    const upload = http.expectOne('/api/pullrequests/import');
    expect((upload.request.body as FormData).get('file')).toBeInstanceOf(File);
    upload.flush({});
    refreshed();
  });

  it('unlocks Scrum Master access only for a correct PIN, and loads reviews with it', () => {
    spyOn(console, 'error');
    const results: boolean[] = [];

    service.verifyAndUnlockSm('0000').subscribe(result => results.push(result));
    http.expectOne('/api/auth/verify-pin').flush({ success: false });
    service.verifyAndUnlockSm('0000').subscribe(result => results.push(result));
    http.expectOne('/api/auth/verify-pin').flush(null, { status: 401, statusText: 'Unauthorized' });
    const failed = jasmine.createSpy('failed');
    service.verifyAndUnlockSm('0000').subscribe({ error: failed });
    http.expectOne('/api/auth/verify-pin').flush(null, { status: 429, statusText: 'Too Many Requests' });
    expect(failed).toHaveBeenCalledTimes(1);
    expect(service.isScrumMaster()).toBeFalse();

    service.verifyAndUnlockSm('1234').subscribe(result => results.push(result));
    http.expectOne('/api/auth/verify-pin').flush({ success: true });
    TestBed.tick();
    http.expectOne('/api/feedback').flush([{ id: 'f1' }]);
    expect(results).toEqual([false, false, true]);
    expect(service.monthlyFeedbacks().length).toBe(1);

    service.refreshAllData();
    http.expectOne('/api/feedback').flush('no', { status: 500, statusText: 'Server Error' });
    store.answerAll(request => request.flush([]));

    service.lockSmSession();
    TestBed.tick();
    expect(service.monthlyFeedbacks()).toEqual([]);
  });

  it('uses the sign-in and coaching endpoints', () => {
    const calls: [() => Observable<unknown>, string, string][] = [
      [() => memberSession.getSession(), 'GET', '/api/auth/session'],
      [() => memberSession.signInMember('CODE'), 'POST', '/api/auth/member'],
      [() => memberSession.signOutMember(), 'DELETE', '/api/auth/member'],
      [() => memberSession.getMyFeedback(), 'GET', '/api/my/feedback'],
      [() => memberSession.issueSignInCode('m1'), 'POST', '/api/teammembers/m1/sign-in-code'],
      [() => insights.getIndividualAi('m1'), 'POST', '/api/aicoach/suggest'],
      [() => insights.getProjectAi('s1'), 'POST', '/api/aicoach/suggest'],
      [() => insights.getCompanyAi(), 'POST', '/api/aicoach/suggest'],
      [() => insights.askCopilot('Hi'), 'POST', '/api/aicoach/ask'],
      [() => insights.getVelocityTrend(), 'GET', '/api/executive-reports/velocity-trend?count=6'],
      [() => insights.getSprintHealth('s1'), 'GET', '/api/executive-reports/sprint/s1/health'],
      [() => insights.getTeamPerformanceSummary(), 'GET', '/api/team-performance/summary?sprintCount=6'],
      [() => insights.getTeamHighlights(), 'GET', '/api/team-performance/highlights?sprintCount=6'],
      [() => insights.getGrowthTrend(), 'GET', '/api/team-performance/growth-trend?sprintCount=8']
    ];

    for (const [call, method, url] of calls) {
      const answered = jasmine.createSpy(url);
      call().subscribe(answered);
      http.expectOne({ method, url }).flush({});
      expect(answered).toHaveBeenCalledTimes(1);
    }
  });

  it('downloads the squad data as JSON', async () => {
    const saved: { name: string; blob?: Blob } = { name: '' };
    spyOn(URL, 'createObjectURL').and.callFake(blob => { saved.blob = blob as Blob; return 'blob:test'; });
    spyOn(URL, 'revokeObjectURL');
    spyOn(HTMLAnchorElement.prototype, 'click').and.callFake(function (this: HTMLAnchorElement) { saved.name = this.download; });

    TestBed.inject(ReportExportService).exportDataJson();

    expect(saved.name).toMatch(/^ScrumPulse_Export_\d{4}-\d{2}-\d{2}\.json$/);
    expect(JSON.parse(await saved.blob!.text()).workItems.length).toBe(2);
  });

  it('opens the sprint export in a new tab', () => {
    const open = spyOn(window, 'open');

    insights.exportSprintCsv('s1');

    expect(open).toHaveBeenCalledWith('/api/executive-reports/sprint/s1/export-csv', '_blank');
  });

  it('reports server errors as HTTP errors to callers that handle them', () => {
    spyOn(console, 'error');
    let failure: unknown;
    memberSession.issueSignInCode('m1').subscribe({ error: error => (failure = error) });
    http.expectOne('/api/teammembers/m1/sign-in-code').flush('no', { status: 403, statusText: 'Forbidden' });

    expect(failure).toBeInstanceOf(ApiError);
  });
});
