import { TestBed } from '@angular/core/testing';
import { Overview, SprintPattern } from '../../core/models/scrum.models';
import { MemberSessionService } from '../../core/services/member-session.service';
import { ThemeService } from '../../core/services/theme.service';
import { rememberReportSaved } from '../../core/utils/remembered-choices';
import { SquadData, SquadHarness } from '../../testing/squad-harness.spec';
import { ANNA, BOB } from '../../testing/squad-data.spec';
import { SprintPulseComponent } from './components/sprint-pulse/sprint-pulse.component';
import { SprintRouteComponent } from './components/sprint-route/sprint-route.component';
import { OverviewComponent } from './overview.component';
import { SprintPulse } from './sprint-pulse';
import { stagesOf } from './squad-work';

const hoursAgo = (hours: number) => new Date(Date.now() - hours * 3_600_000).toISOString();
const SPRINT = { id: 's1', name: 'Sprint 7', goal: 'Pay by invoice.', isActive: true, startDate: hoursAgo(200), endDate: hoursAgo(-200), committedStoryPoints: 10 };
const item = (id: string, change = {}) => ({
  id, key: `SP-${id}`, title: `Title ${id}`, type: 'UserStory', status: 'InProgress', priority: 'Medium', storyPoints: 3, assigneeId: 'm1', assigneeName: 'Anna (Dev)', sprintId: 's1', createdAtUtc: hoursAgo(90), ...change
});
const pattern = (change: Partial<SprintPattern> = {}): SprintPattern => ({
  id: 'carry-over', name: 'Carry-over', state: 'Recurring', trend: 'Worsening', unit: '%', limit: 20, meaning: 'were not finished', question: 'Why?',
  values: [{ sprint: 'Sprint 5', value: 10 }, { sprint: 'Sprint 6', value: 40 }, { sprint: 'Sprint 7', value: null }], ...change
});
const overview = (change: Partial<Overview> = {}): Overview => ({ lastSyncedAtUtc: hoursAgo(72), sprintsChecked: 3, patternsChecked: 5, patterns: [], ...change });

describe('Overview', () => {
  let squad: SquadHarness;

  beforeEach(() => (squad = new SquadHarness().inSquad('A', 'Payslip squad')));
  afterEach(() => localStorage.clear());

  const reader = (element: HTMLElement) => (selector: string) =>
    [...element.querySelectorAll(selector)].map(found => found.textContent!.replace(/\s+/g, ' ').trim());

  async function open(data: SquadData = {}, answer: Overview | number = overview(), memberName: string | null = null) {
    squad.load({ sprints: [SPRINT], members: [ANNA, BOB], ...data });
    TestBed.inject(MemberSessionService).memberName.set(memberName);
    const { fixture, component } = squad.render(OverviewComponent);
    const settle = async () => { await fixture.whenStable(); fixture.detectChanges(); };
    const reply = async (body: Overview | number) => {
      const request = squad.http.expectOne('/api/overview');
      if (typeof body === 'number') request.flush('no', { status: body, statusText: 'x' });
      else request.flush(body);
      await settle();
    };
    await reply(answer);

    const element = fixture.nativeElement as HTMLElement;
    const click = async (selector: string) => { element.querySelector<HTMLElement>(selector)!.click(); await settle(); };
    /** Everything in the stages, whether it is open or not. */
    const keys = () => component.stages().flatMap(({ items }) => items.map(entry => entry.item.key));
    const circles = () => [...element.querySelectorAll('.circle')].map(circle => circle.getAttribute('aria-label'));
    return { component, element, texts: reader(element), click, settle, reply, keys, circles };
  }

  it('greets somebody who signed in and starts with their work', async () => {
    const { component, texts, keys } = await open({ workItems: [item('1'), item('2', { assigneeId: 'm2' })] }, overview(), 'Anna');

    expect(texts('h2')).toEqual(['Welcome back, Anna']);
    expect(component.personId()).toBe('m1');
    expect(keys()).toEqual(['SP-1']);
  });

  it('shows the whole squad to everybody else', async () => {
    const { component, texts, settle, keys, circles } = await open({
      workItems: [item('1'), item('2', { assigneeId: 'm2', status: 'PrCreated', prReviewerId: 'm1' }), item('3', { status: 'PrCreated' })]
    });

    expect(texts('.welcome-head p')).toEqual(['Sprint 7: Pay by invoice.']);
    expect(texts('.chips li')).toEqual(['Synced 3 days ago', '2 waiting for a review']);
    expect(circles()).toEqual(['1 item in building', '2 items in review']);

    component.personField().value.set('m1');
    await settle();
    expect(texts('.chips li')[1]).toBe('1 waiting for a review by Anna');
    expect(keys()).toEqual(['SP-1', 'SP-3']);
  });

  it('finds work by key, title or person', async () => {
    const { component, settle, keys } = await open({ workItems: [item('1'), item('2', { title: 'Export', assigneeName: undefined })] });

    for (const [words, expected] of [['sp-1', ['SP-1']], ['EXPORT ', ['SP-2']], ['anna', ['SP-1']], ['zzz', []]] as const) {
      component.searchField().value.set(words);
      await settle();
      expect(keys()).toEqual([...expected]);
    }
  });

  it('lets the items out of a circle, and says what each one is', async () => {
    const { texts, click, element } = await open({
      workItems: [item('1', { boardState: 'Active', parentKey: 'SP-9', prUrl: 'https://example.com/7', prNumber: '#7', prReviewerName: 'Bob', estimatedHours: 6, externalUrl: 'https://example.com/1' })],
      blockers: [{ id: 'b1', title: 'VPN', workItemId: '1', isResolved: false, hoursWaiting: 2 }]
    });
    const details = 'app-work-item-details';

    expect(element.querySelector('.circle')!.getAttribute('aria-label')).toBe('1 item in building, some are blocked');
    await click('.circle');
    expect([texts('.bubble').length, texts('.popup').length]).toEqual([1, 0]);
    await click('.bubble');
    expect([texts('.popup > b'), texts('.popup-person'), texts('.popup-news')]).toEqual([['Title 1'], ['AN Anna'], ['Blocked: VPN']]);
    expect(texts(`${details} h4`)).toEqual(['Title 1']);
    expect(texts(`${details} dd`)).toEqual(['Medium', '3', '6 h', 'Bob', 'SP-9', 'Active']);
    expect(texts(`${details} .blocker`)).toEqual(['VPN Blocked for 2 hours']);
    expect(texts(`${details} .links a`)).toEqual(['Pull request #7', 'Open on the board', 'Go to work items']);
    expect(element.querySelector('.bubble')!.getAttribute('aria-label')).toBe('SP-1 Title 1. Anna (Dev). Blocked: VPN');

    await click('.bubble');
    expect(texts(`${details}, .popup`)).toEqual([]);
    await click('.circle');
    expect(texts('.bubble')).toEqual([]);
    await click('.directions li button');
    expect(texts('.popup > b')).toEqual(['Title 1']);
    await click(`${details} .close`);
    expect(texts(`${details}, .popup`)).toEqual([]);
  });

  it('keeps the popup of somebody near the top on the map', async () => {
    const { texts, click, element } = await open({ workItems: [item('1', { status: 'Done', assigneeName: undefined })] });

    await click('.circle');
    await click('.bubble');
    expect(element.querySelector('.popup')!.classList.contains('below')).toBeTrue();
    expect(texts('.popup-person')[0]).toContain('Nobody yet');
  });

  it('shows all items of a stage at once, and folds them again', async () => {
    const { texts, click, circles } = await open({ workItems: Array.from({ length: 9 }, (_, index) => item(String(index), { status: 'Backlog' })) });
    const listed = () => texts('.directions details[open] li').length;
    expect([circles(), texts('.bubble').length, listed()]).toEqual([['9 items in planned'], 0, 0]);

    await click('.circle');
    expect([texts('.bubble').length, listed()]).toEqual([9, 9]);
    await click('.bubble');
    await click('.dimmed');
    expect([texts('.bubble').length, listed(), texts('app-work-item-details').length]).toEqual([0, 0, 0]);

    await click('.more-items');
    expect(texts('.bubble').length).toBe(9);
    await click('.circle');
    expect(texts('.bubble').length).toBe(0);
  });

  it('warns where work is slow', async () => {
    const { texts, element, click } = await open({
      workItems: [...[1, 2, 3].map(id => item(`${id}`, { status: 'PrCreated', daysInCurrentStatus: 5 })), item('4', { title: 'SP-4', daysInCurrentStatus: 2.5 })]
    });

    expect(texts('.notice')).toEqual(['Slow in review 3 items wait 5 days on average']);
    expect(texts('summary .traffic')).toEqual(['3 days on average', '5 days on average']);
    await click('.circle.slow');
    expect(element.querySelector<HTMLElement>('.bubble')!.title).toBe('SP-4. Anna (Dev). In progress for 3 days');
    expect(element.querySelectorAll('.circle.stuck').length).toBe(1);
  });

  it('has a plain list as well', async () => {
    const { texts, click, keys, component, settle } = await open({ workItems: Array.from({ length: 12 }, (_, index) => item(String(index), index === 0 ? { assigneeId: undefined, assigneeName: undefined } : {})) });

    await click('.view-switch button:last-child');
    expect(texts('.item-list li').length).toBe(12);
    expect(texts('.item-list li')[0]).toBe('SP-0 Title 0Nobody yetIn progress');
    await click('.item-list button');
    expect(texts('app-work-item-details .person b')).toEqual(['Nobody yet']);
    await click('app-work-item-details .close');

    component.searchField().value.set('nothing like this');
    await settle();
    expect(texts('.item-list li')).toEqual(['No work found.']);
    await click('.view-switch button:first-child');
    expect(keys()).toEqual([]);
  });

  describe('arrival', () => {
    const daysFromNow = (days: number) => new Date(Date.now() + days * 86_400_000).toISOString();
    const sprint = { ...SPRINT, startDate: daysFromNow(-14), endDate: daysFromNow(14), committedStoryPoints: 20 };
    const done = (points: number) => [item('1', { status: 'Done', storyPoints: points, completedAtUtc: daysFromNow(-7) })];

    it('is sooner by plane and later on foot', async () => {
      const { texts, click, element } = await open({ sprints: [sprint], workItems: done(10) });
      const news = () => [texts('.card span')[0], texts('.card p')[0]];

      expect(news()[0]).toBe('By car, at the pace so far');
      expect([...element.querySelectorAll('.travel button')].map(button => button.getAttribute('aria-label')!.split(',')[0])).toEqual(['On foot', 'By car', 'By plane']);
      expect(element.querySelectorAll('.vehicle').length).toBe(1);
      await click('.travel button:first-child');
      expect(news()[0]).toBe('On foot, at half the pace');
      expect(news()[1]).toMatch(/^\d+ working days late, 1\d of 20 points in time$/);
      expect(element.querySelector('.walking')).not.toBeNull();
      await click('.travel button:last-child');
      expect(news()[0]).toBe('By plane, if every day were like the best one');
      expect(news()[1]).toMatch(/^All 20 points, \d+ working days early$/);
      expect(element.querySelector('path.flight')).not.toBeNull();
    });

    it('is not promised without a reason', async () => {
      expect((await open({ sprints: [sprint], workItems: [item('1')] })).texts('.card strong, .card p')).toEqual(['Not in sight', 'Too little is finished to say when']);
    });

    it('is over when everything is done', async () => {
      expect((await open({ sprints: [sprint], workItems: done(20) })).texts('.card p')).toEqual(['Everything planned is done']);
    });

    it('is the end of the sprint in its first days', async () => {
      const { texts } = await open({ sprints: [{ ...sprint, startDate: daysFromNow(0) }], workItems: done(3) });

      expect(texts('.card span, .card p')).toEqual(['Planned arrival', 'The forecast starts on the third day']);
      expect(texts('.travel')).toEqual([]);
    });

    it('says how many days early or late in good English', () => {
      const day = (date: string, points: number, isFuture = false) => ({ date, x: 0, moves: 0, points, isToday: false, isFuture });
      const news = (planned: number, future: number) => {
        const days = [day('2026-03-02', 4), day('2026-03-03', 4), day('2026-03-04', 4), ...Array.from({ length: future }, (_, index) => day(`2026-03-${10 + index}`, 0, true))];
        const pulse = { days, line: '', delivered: 12, planned, silentDays: 0, daysLeft: future, daysOff: new Set(), forecast: { points: 20, state: 'On track' } };
        return reader(squad.render(SprintRouteComponent, { stages: stagesOf([], []), sprint: SPRINT, pulse }).fixture.nativeElement)('.card p')[0];
      };

      expect([news(20, 1), news(20, 2), news(20, 3), news(16, 3)]).toEqual([
        '1 working day late, 16 of 20 points in time', 'All 20 points, just in time', 'All 20 points, 1 working day early', 'All 16 points, 2 working days early'
      ]);
    });
  });

  it('remembers whether the map is a satellite picture', async () => {
    const { element, click, texts } = await open();
    const city = () => element.querySelector('img.city')!.getAttribute('src');
    TestBed.inject(ThemeService).setTheme('dark');
    await click('.view-switch button:first-child');
    expect([city(), texts('.map-switch')[0]]).toEqual(['maps/night.svg', 'Satellite']);

    TestBed.inject(ThemeService).setTheme('light');
    await click('.map-switch');
    expect([city(), texts('.map-switch')[0]]).toEqual(['maps/satellite.webp', 'Map']);
    await click('.map-switch');
    expect(city()).toBe('maps/day.svg');

    await click('.map-switch');
    const again = squad.render(OverviewComponent).fixture.nativeElement as HTMLElement;
    expect(again.querySelector('img.city')!.getAttribute('src')).toBe('maps/satellite.webp');
  });

  it('shows only the figures and problems of the chosen person', async () => {
    const own = { assigneeId: 'm1', isCompleted: false };
    const { component, texts, settle } = await open({
      workItems: [item('1', { daysInCurrentStatus: 5 }), item('2', { assigneeId: 'm2', daysInCurrentStatus: 9 })],
      blockers: [{ id: 'b1', title: 'VPN', raisedById: 'm1', hoursWaiting: 9, isSlaBreached: true }, { id: 'b2', title: 'Licence', raisedById: 'm2', hoursWaiting: 9 }],
      pullRequests: [{ id: 'p1', authorId: 'm1', sprintId: 's1', prUrl: '' }, { id: 'p2', authorId: 'm2', sprintId: 's1', prUrl: '' }],
      actions: [{ id: 'a1', ...own }, { id: 'a2', ...own, assigneeId: 'm2' }],
      techDebt: [{ id: 't1', ...own }, { id: 't2', ...own, assigneeId: 'm2' }]
    });
    expect(texts('.figure strong')).toEqual(['2', '2', '2', '4']);
    expect(texts('.attention li > span')).toEqual(['VPN', 'SP-2 Title 2', 'SP-1 Title 1', 'Licence']);

    component.personField().value.set('m1');
    await settle();
    expect(texts('.figure strong')).toEqual(['1', '1', '1', '2']);
    expect(texts('.attention li > span')).toEqual(['VPN', 'SP-1 Title 1']);
    expect(texts('.attention li.urgent').length).toBe(1);
  });

  it('shows the latest kudos', async () => {
    const card = { id: 'k1', senderName: 'Bob', receiverName: 'Anna (Dev)', message: 'Older', createdAtUtc: '2026-03-01T10:00:00Z' };
    const { texts } = await open({ kudos: [card, { ...card, id: 'k2', message: 'Great help', createdAtUtc: '2026-03-04T10:00:00Z' }] });

    expect([texts('.kudos blockquote'), texts('.kudos p')]).toEqual([['Great help'], ['Bob to Anna, 4 Mar']]);
  });

  it('explains a pattern with its figures', async () => {
    const { texts, element } = await open({}, overview({
      patterns: [
        pattern(),
        pattern({ id: 'slow', state: 'Emerging', trend: 'Improving', unit: 'h' }),
        pattern({ id: 'steady', state: 'Possible', trend: 'Steady' }),
        pattern({ id: 'first', trend: null, values: [{ sprint: 'Sprint 6', value: 40 }] })
      ]
    }));

    expect(texts('.tag')).toEqual(['Keeps coming back', 'New', 'Maybe', 'Keeps coming back']);
    expect(texts('.pattern > p:first-of-type')).toEqual(['40% were not finished in Sprint 6.', '40 were not finished in Sprint 6.', '40% were not finished in Sprint 6.', '40% were not finished in Sprint 6.']);
    expect(texts('.trend')).toEqual(['Worsening', 'Improving', 'Steady']);
    expect([...element.querySelectorAll<HTMLElement>('.pattern:first-child .bar')].map(bar => [bar.title, bar.classList.contains('present')])).toEqual([
      ['Sprint 5: 10 %', false], ['Sprint 6: 40 %', true], ['Sprint 7: no data', false]
    ]);
    expect(texts('.intro')).toEqual(['5 checked in the last 3 sprints.']);
  });

  it('works for a squad that has just started', async () => {
    const { texts } = await open({ sprints: [], members: [] }, overview({ lastSyncedAtUtc: null, sprintsChecked: 0, patternsChecked: 0 }));

    expect(texts('.welcome-head p')).toEqual(['No sprint is running.']);
    expect(texts('app-sprint-pulse')).toEqual([]);
    expect(texts('.card')).toEqual([]);
    expect(texts('.chips li')[0]).toBe('Connect a board');
    expect(texts('.attention li')).toEqual(['Nothing is stuck.']);
    expect(texts('.kudos')).toEqual(['Nobody got kudos yet. Thank somebody']);
    expect(texts('.intro')[0]).toContain('not enough data yet');
  });

  it('says so when nothing stands out', async () => {
    const { texts } = await open({ sprints: [{ ...SPRINT, goal: '' }] }, overview({ sprintsChecked: 1 }));

    expect(texts('.welcome-head p')).toEqual(['Sprint 7']);
    expect(texts('.intro')).toEqual(['5 checked in the last sprint. None of them stands out.']);
  });

  it('can load the patterns again after a failure', async () => {
    spyOn(console, 'error');
    const { texts, click, reply } = await open({}, 500);
    expect(texts('[role=alert]')[0]).toContain('could not be loaded');

    await click('[role=alert] button');
    await reply(overview());

    expect(texts('app-sprint-patterns').length).toBe(1);
  });

  it('loads the patterns again together with everything else', async () => {
    const { reply, texts } = await open();

    squad.state.refreshAllData();
    TestBed.tick();
    await reply(overview({ patternsChecked: 0 }));

    expect(texts('.intro')[0]).toContain('not enough data yet');
  });

  it('reminds a Scrum Master of the developer report', async () => {
    squad.asScrumMaster();
    expect((await open()).texts('.chips li')[2]).toBe('Developer report');

    rememberReportSaved(hoursAgo(50));
    expect(reader(squad.render(OverviewComponent).fixture.nativeElement)('.chips li')[2]).toBe('Report saved 2 days ago');
  });

  describe('pulse', () => {
    const day = { date: '2026-03-04', x: 500, moves: 1, points: 0, isToday: false, isFuture: false };
    const show = (change: Partial<SprintPulse>) => reader(squad.render(SprintPulseComponent, {
      pulse: { days: [day], line: 'M0 104', delivered: 5, planned: 10, silentDays: 0, daysLeft: 1, forecast: null, ...change }
    }).fixture.nativeElement);

    it('shows each day with what happened', () => {
      const texts = show({ days: [day, { ...day, date: '2026-03-05', moves: 3, points: 8, isToday: true }, { ...day, date: '2026-03-06', isFuture: true }] });

      expect(texts('.days li')).toEqual(['Wed 41 step forward, 0 points done', '+8Thu 53 steps forward, 8 points done', 'Fri 6Still to come']);
      expect(texts('.today').length).toBe(1);
    });

    it('says how the sprint is going', () => {
      const texts = show({ forecast: { points: 6, state: 'At risk' }, silentDays: 2, daysLeft: 3 });

      expect(texts('.outcome p')).toEqual(['50% 5 of 10 points done', 'At risk. At this pace 6 points will be done at the end.', '3 working days left, 2 days without any progress.']);
      expect(texts('.at-risk').length).toBe(1);
    });

    it('waits with the forecast', () => {
      const texts = show({ planned: 0, delivered: 0, days: [], silentDays: 1 });

      expect(texts('.outcome p')).toEqual(['0% 0 of 0 points done', 'The forecast appears on the third day.', '1 working day left, 1 day without any progress.']);
    });

    it('does not draw more than everything', () => {
      const { fixture } = squad.render(SprintPulseComponent, { pulse: { days: [day], line: '', delivered: 15, planned: 10, silentDays: 0, daysLeft: 0, forecast: null } });

      expect(fixture.nativeElement.querySelector('.progress span').style.width).toBe('100%');
    });
  });
});
