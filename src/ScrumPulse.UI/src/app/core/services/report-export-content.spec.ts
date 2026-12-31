import { TestBed } from '@angular/core/testing';
import { SquadHarness } from '../../testing/squad-harness.spec';
import { ExportFilterOptions, ReportExportService } from './report-export.service';
import { ScrumStateService } from './scrum-state.service';

const settle = () => new Promise(resolve => setTimeout(resolve));

describe('Exported reports', () => {
  let squad: SquadHarness;
  let service: ReportExportService;
  const inMarch = '2026-03-04T10:00:00';
  const inJune = '2026-06-04T10:00:00';
  const long = 'x'.repeat(60);

  const full = (id: string, date: string, member = 'm1', sprintId = 's1') => ({
    workItems: { id: `w-${id}`, key: 'SP-1', title: long, type: 'Bug', status: 'Done', storyPoints: 5, assigneeId: member, sprintId, createdAtUtc: date, pickedUpAtUtc: date, prCreatedAtUtc: date, prApprovedAtUtc: date, prMergedAtUtc: date, qaStartedAtUtc: date, completedAtUtc: date, assigneeName: 'Anna', prNumber: '#1', prBranch: 'b', targetBranch: 'main', pickupLatencyHours: 1, devCycleTimeHours: 1, prReviewLatencyHours: 1, prMergeLatencyHours: 1, qaTestingLatencyHours: 1, totalCycleTimeHours: 1, dorAcceptanceCriteriaDefined: true, dodUnitTestsPassed: true, dodPeerReviewCompleted: true, dodMergedToMaster: true, dodStagingVerified: true, isEscapedDefect: true },
    pullRequests: { id: `p-${id}`, prNumber: '#1', prTitle: long, authorId: member, authorName: 'Anna', sprintId, sprintName: 'One', totalCommentsCount: 4, actionableCommentsCount: 1, reviewStatus: 'Merged', createdAtUtc: date },
    standups: { id: `d-${id}`, teamMemberId: member, teamMemberName: 'Anna', standupDate: date, yesterdaySummary: long, todayPlan: long, blockersText: 'VPN', moodScore: 4 },
    leaves: { id: `l-${id}`, teamMemberId: member, teamMemberName: 'Anna', startDate: date, endDate: date, leaveSlot: 'FirstHalf', leaveType: 'Sick Leave', totalDays: 0.5, isApproved: true, reason: 'Dentist' },
    reviews: { id: `f-${id}`, teamMemberId: member, teamMemberName: 'Anna', monthYear: date.slice(0, 7), createdAtUtc: date, smRating: 4, happinessIndex: 5, scrumMasterFeedback: long, actionItems: long },
    kudos: { id: `k-${id}`, senderId: 'm2', receiverId: member, senderName: 'Bob', receiverName: 'Anna', badge: 'TeamPlayer', message: long, createdAtUtc: date },
    techTalks: { id: `x-${id}`, topic: 'Signals', presenterId: member, presenterName: 'Anna', talkDate: date, durationMinutes: 30, keyTakeaways: long },
    blockers: { id: `b-${id}`, title: 'VPN', category: 'EnvironmentAccess', sprintId, slaHoursLimit: 4, blockedHours: 2, isResolved: true, resolutionNotes: 'Fixed', raisedByName: 'Anna' }
  });

  /** Rows with every optional value left out. */
  const bare = {
    workItems: { id: 'w-bare', key: 'SP-2', title: 'Short', status: 'Backlog', totalCycleTimeHours: 3 },
    pullRequests: { id: 'p-bare', prNumber: '#2', prTitle: 'Short' },
    standups: { id: 'd-bare', yesterdaySummary: 'a', todayPlan: 'b' },
    leaves: { id: 'l-bare', leaveSlot: 'SecondHalf' },
    reviews: { id: 'f-bare', scrumMasterFeedback: 'a', actionItems: 'b' },
    kudos: { id: 'k-bare', message: 'a', badge: 'TeamPlayer' },
    techTalks: { id: 'x-bare', topic: 'a' },
    blockers: { id: 'b-bare', title: 'a' }
  };

  type Rows = ReturnType<typeof full>;
  function load(...rows: Partial<Rows | typeof bare>[]): void {
    const pick = (name: keyof Rows) => rows.map(row => (row as Rows)[name]).filter(Boolean);
    squad.load({
      members: [{ id: 'm1', name: 'Anna (Dev)', role: 'Developer' }, { id: 'm2', name: 'Bob', role: 'QaEngineer' }],
      workItems: pick('workItems'), pullRequests: pick('pullRequests'), standups: pick('standups'), leaves: pick('leaves'),
      reviews: pick('reviews'), kudos: pick('kudos'), techTalks: pick('techTalks'), blockers: pick('blockers')
    });
  }

  const options = (timeScopeType: ExportFilterOptions['timeScopeType'], rest: Partial<ExportFilterOptions> = {}): ExportFilterOptions => ({ memberId: 'ALL', timeScopeType, ...rest });
  const counts = (filter: ExportFilterOptions) => {
    const data = service.filterData(filter);
    return [data.workItems, data.prLogs, data.standups, data.leaves, data.reviews, data.kudos, data.techTalks].map(list => list.length);
  };

  beforeEach(() => {
    squad = new SquadHarness().load({ sprints: [{ id: 's1', name: 'One', isActive: true, startDate: '2026-03-02', endDate: '2026-03-13' }] });
    service = TestBed.inject(ReportExportService);
  });

  it('includes only what falls in the chosen period', () => {
    load(full('march', inMarch), full('june', inJune, 'm2', 's2'), bare);

    expect(counts(options('ALL'))).toEqual(Array(7).fill(3));
    expect(counts(options('MONTH', { month: '2026-03' }))).toEqual(Array(7).fill(1));
    expect(counts(options('QUARTER', { quarter: '2026-Q2' })).filter((_, index) => index !== 4)).toEqual(Array(6).fill(1));
    expect(counts(options('QUARTER', { quarter: '2025-Q2' }))[0]).toBe(0);
    expect(counts(options('QUARTER', { quarter: 'bad' }))[0]).toBe(0);
    expect(counts(options('CUSTOM', { startDate: '2026-03-01', endDate: '2026-03-31' }))).toEqual(Array(7).fill(1));
    expect(counts(options('CUSTOM', { startDate: '2026-04-01' }))).toEqual(Array(7).fill(1));
    expect(counts(options('CUSTOM'))).toEqual(Array(7).fill(2));
    expect(counts(options('SPRINT', { sprintId: 's1' })).slice(0, 2)).toEqual([1, 1]);
    expect(counts({ ...options('ALL'), memberId: 'm1' })).toEqual([1, 1, 1, 1, 1, 1, 1]);
    expect(service.filterData(options('SPRINT', { sprintId: 's1' })).blockers.length).toBe(1);

    load({ workItems: { ...full('x', 'not a date').workItems } });
    expect([counts(options('MONTH', { month: '2026-03' }))[0], counts(options('QUARTER', { quarter: '2026-Q1' }))[0], counts(options('CUSTOM'))[0]]).toEqual([0, 0, 0]);
  });

  it('names the selection', () => {
    load();
    const label = (filter: ExportFilterOptions) => service.filterData(filter).scopeLabel;
    expect([label(options('ALL')), label(options('SPRINT', { sprintId: 's1' })), label(options('SPRINT')), label(options('MONTH', { month: '2026-03' })), label(options('QUARTER', { quarter: '2026-Q1' })), label(options('CUSTOM')), label(options('CUSTOM', { startDate: 'a', endDate: 'b' }))]).toEqual(['All History', 'Sprint: One', 'All Sprints', 'Month: 2026-03', 'Quarter: 2026-Q1', 'Custom: Start to Present', 'Custom: a to b']);
    expect([service.filterData({ ...options('ALL'), memberId: 'm1' }).memberLabel, service.filterData({ ...options('ALL'), memberId: 'gone' }).memberLabel]).toEqual(['Anna (Developer)', 'Whole squad']);
  });

  it('expects no standup on a public holiday of the person', () => {
    squad.load({ members: [{ id: 'm1', location: 'Pune' }], holidays: [{ id: 'h1', date: '2026-03-03', location: 'Pune' }, { id: 'h2', date: '2026-03-04', location: 'Oslo' }] });
    const result = service.calculateStandupCompliance('m1', options('CUSTOM', { startDate: '2026-03-02', endDate: '2026-03-04' }), [], [], []);
    expect([result.expectedDays, result.leaveDays, result.missedDates]).toEqual([2, 0, ['2026-03-02', '2026-03-04']]);
  });

  it('counts missed standups, except on leave, weekends and future days', () => {
    const sprint = { id: 's1', isActive: true, startDate: '2026-03-02', endDate: '2026-03-08' };
    const standup = (standupDate: string, teamMemberId = 'm1') => ({ teamMemberId, standupDate });
    const check = (filter: ExportFilterOptions, sprints: object[] = [sprint], memberId = 'm1') =>
      service.calculateStandupCompliance(memberId, filter, [standup('2026-03-02'), standup('2026-03-03', 'm2'), standup('bad'), standup('')] as never, [{ teamMemberId: 'm1', startDate: '2026-03-04', endDate: '2026-03-04' }, { teamMemberId: 'm1' }, { teamMemberId: 'm2', startDate: '2026-03-05', endDate: '2026-03-05' }] as never, sprints as never);

    expect(check(options('SPRINT', { sprintId: 's1' }))).toEqual({ expectedDays: 4, loggedDays: 1, missedDays: 3, leaveDays: 1, complianceRate: 25, missedDates: ['2026-03-03', '2026-03-05', '2026-03-06'] });
    spyOn(TestBed.inject(ScrumStateService), 'squadMembers').and.returnValue([{ id: 'm1', role: 'Developer' }, { id: 'm2', role: 'QaEngineer' }, { id: 'm3', role: 'ProductOwner' }] as never);
    expect(check(options('SPRINT', { sprintId: 's1' }), [sprint], 'ALL')).withContext('each person counts, also when another one logged or is away')
      .toEqual({ expectedDays: 8, loggedDays: 2, missedDays: 6, leaveDays: 2, complianceRate: 25, missedDates: ['2026-03-02', '2026-03-03', '2026-03-04', '2026-03-05', '2026-03-06'] });
    expect(check(options('MONTH', { month: '2026-03' })).leaveDays).toBe(1);
    expect(check(options('QUARTER', { quarter: '2026-Q1' })).loggedDays).toBe(1);
    expect(check(options('CUSTOM', { startDate: '2026-03-02', endDate: '2026-03-02' }))).toEqual(jasmine.objectContaining({ expectedDays: 1, complianceRate: 100 }));
    expect(check(options('CUSTOM', { startDate: '2026-03-04', endDate: '2026-03-04' })).complianceRate).toBe(100);
    expect(check(options('ALL')).expectedDays).toBe(4);
    expect(check(options('ALL'), []).expectedDays).toBeGreaterThan(5);
    expect(check(options('SPRINT'), []).expectedDays).toBeGreaterThan(5);
    expect(check(options('ALL'), [{ isActive: true, startDate: '2026-03-02' }]).loggedDays).toBe(1);
    expect(check(options('CUSTOM', { startDate: '2099-01-05' })).expectedDays).toBeLessThanOrEqual(1);
    expect(check(options('CUSTOM', { startDate: '2026-03-02', endDate: '2099-01-05' })).expectedDays).toBeLessThan(20_000);
    expect(check(options('CUSTOM', { startDate: 'March 2, 2026', endDate: '2026-03-02' })).loggedDays).toBe(1);
  });

  /** Catches the file at the moment the browser would save it. */
  async function download(run: () => Promise<unknown>): Promise<{ name: string; text: string }> {
    let blob: Blob | undefined;
    let name = '';
    spyOn(URL, 'createObjectURL').and.callFake(object => { blob = object as Blob; return 'blob:test'; });
    spyOn(URL, 'revokeObjectURL');
    const save = function (this: HTMLAnchorElement) { name = this.download; };
    spyOn(HTMLAnchorElement.prototype, 'click').and.callFake(save);
    spyOn(HTMLAnchorElement.prototype, 'dispatchEvent').and.callFake(function (this: HTMLAnchorElement) { name = this.download; return true; });
    await run();
    await settle();
    return { name, text: blob ? new TextDecoder('latin1').decode(await blob.arrayBuffer()) : '' };
  }

  it('writes an Excel workbook', async () => {
    load(full('a', inMarch), { ...full('b', inMarch), leaves: { ...full('b', inMarch).leaves, leaveSlot: 'FullDay' } }, bare, { workItems: { ...bare.workItems, status: 'Done' }, kudos: { ...bare.kudos, badge: 'Unknown' } } as never);
    const file = await download(() => service.exportToExcel(options('ALL')));
    expect(file.name).toBe('ScrumPulse_Whole_squad_All_History.xlsx');
    expect(file.text.startsWith('PK')).toBeTrue();
  });

  it('writes a PDF with every section', async () => {
    load(bare, { workItems: { ...bare.workItems, status: 'Done', totalCycleTimeHours: undefined }, kudos: { ...bare.kudos, badge: 'Unknown' } } as never, ...Array.from({ length: 12 }, (_, index) => full(String(index), inMarch)), { leaves: { ...full('z', inMarch).leaves, leaveSlot: 'FullDay' } });
    const file = await download(() => service.exportToPdf(options('ALL')));
    expect(file.text.startsWith('%PDF')).toBeTrue();
    expect(file.text.match(/\/Type \/Page\b/g)!.length).toBeGreaterThan(1);
  });

  it('writes both files when there is nothing to report', async () => {
    load();
    const nothing = options('CUSTOM', { startDate: '2026-03-07', endDate: '2026-03-08' });
    const file = await download(() => Promise.all([service.exportToExcel(nothing), service.exportToPdf(nothing)]));
    expect(file.text.length).toBeGreaterThan(500);
  });
});
