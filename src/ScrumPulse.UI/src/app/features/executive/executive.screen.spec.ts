import { TestBed, fakeAsync, tick } from '@angular/core/testing';
import { InsightsService } from '../../core/services/insights.service';
import { SquadHarness } from '../../testing/squad-harness.spec';
import { OLD_SPRINT, SPRINT } from '../../testing/squad-data.spec';
import { ReportPreviewComponent } from './components/report-preview/report-preview.component';
import { SprintComparisonComponent } from './components/sprint-comparison/sprint-comparison.component';
import { ExecutiveComponent } from './executive.component';

let squad: SquadHarness;

describe('ExecutiveComponent', () => {
  beforeEach(() => (squad = new SquadHarness()));
  afterEach(() => localStorage.clear());

  const AI = '/api/aicoach/suggest';
  const TREND = '/api/executive-reports/velocity-trend?count=6';
  const fail = { status: 500, statusText: 'Server Error' };

  function open() {
    const { component } = squad.render(ExecutiveComponent);
    squad.http.match(() => true).forEach(request => request.flush({ sprints: [], factors: [], keyFindings: [], recommendations: [] }));
    return component;
  }

  it('loads figures for the sprint, or company figures when there is none', () => {
    const component = open();
    expect(component.sprintHealth()).toBeNull();
    expect(component.selectedSprintId()).toBe('ALL');

    squad.load({ sprints: [SPRINT, OLD_SPRINT] });
    component.loadExecutiveMetrics();
    squad.http.expectOne(TREND).flush({ sprints: [] });
    squad.http.expectOne('/api/executive-reports/sprint/s1/health').flush({ sprintName: 'One', factors: [] });
    expect(component.sprintHealth()?.sprintName).toBe('One');
    component.selectedSprintId.set('s2');
    expect(component.selectedSprintId()).toBe('s2');
  });

  it('follows the sprint that arrives later, and ignores the slow answer about the company', () => {
    const { component, fixture } = squad.render(ExecutiveComponent);
    const aboutCompany = squad.http.expectOne(AI);
    squad.load({ sprints: [SPRINT] });
    fixture.detectChanges();

    expect(aboutCompany.cancelled).toBeTrue();
    const aboutSprint = squad.http.expectOne(request => request.url === AI && request.body.level === 'Project');
    aboutSprint.flush({ title: 'Sprint', keyFindings: [], recommendations: [] });
    squad.http.expectOne('/api/executive-reports/sprint/s1/health').flush({ sprintName: 'One', factors: [] });
    expect(component.aiData()?.title).toBe('Sprint');
    expect(component.sprintHealth()?.sprintName).toBe('One');
  });

  it('says what could not be loaded', () => {
    spyOn(console, 'error');
    const component = open();
    squad.load({ sprints: [SPRINT] });

    component.loadExecutiveMetrics();
    squad.http.expectOne(TREND).flush('no', fail);
    expect(component.metricsError()).toContain('velocity trend');
    squad.http.expectOne('/api/executive-reports/sprint/s1/health').flush('no', fail);
    expect(component.metricsError()).toContain('sprint health');
    expect(component.loadingMetrics()).toBeFalse();
  });

  it('asks for insight at the level that is selected and allowed', () => {
    spyOn(console, 'error');
    const component = open();
    const level = (reply: 'ok' | 'fail' = 'ok') => {
      component.refreshAiIntelligence();
      const request = squad.http.expectOne(AI);
      if (reply === 'ok') request.flush({ level: request.request.body.level, keyFindings: [], recommendations: [] });
      else request.flush('no', fail);
      expect(component.loadingAi()).toBeFalse();
      return request.request.body.level;
    };

    expect([level(), level('fail')]).toEqual(['Company', 'Company']);
    squad.load({ sprints: [SPRINT] });
    expect([level(), level('fail')]).toEqual(['Project', 'Project']);
    component.selectedTimeScope.set('MONTH');
    expect([level(), level('fail')]).toEqual(['Company', 'Company']);
    component.selectedMemberId.set('m1');
    expect(level()).toBe('Company');
    squad.asScrumMaster();
    expect([level(), level('fail')]).toEqual(['Individual', 'Individual']);
  });

  it('says so when a report cannot be created', async () => {
    const warn = spyOn(console, 'warn');
    const component = open();
    const service = (component as unknown as { exportService: { exportToExcel: () => Promise<void> } }).exportService;
    spyOn(service, 'exportToExcel').and.rejectWith(new Error('chunk is gone'));

    await component.exportExcel();

    expect(squad.error).toHaveBeenCalledOnceWith('Report Not Created', 'Reload the page and try again.');
    expect(warn).toHaveBeenCalledTimes(1);
  });

  it('exports with the filters on screen', () => {
    squad.load({ sprints: [SPRINT] });
    const component = open();
    const service = (component as unknown as { exportService: { exportToExcel: (options: object) => Promise<void>; exportToPdf: (options: object) => Promise<void> } }).exportService;
    const excel = spyOn(service, 'exportToExcel').and.resolveTo();
    const pdf = spyOn(service, 'exportToPdf').and.resolveTo();
    const csv = spyOn(TestBed.inject(InsightsService), 'exportSprintCsv');

    const options = (scope: 'SPRINT' | 'MONTH' | 'QUARTER' | 'CUSTOM' | 'ALL') => {
      component.selectedTimeScope.set(scope);
      return Object.entries(component.currentOptions()).filter(([, value]) => value !== undefined).map(([key]) => key);
    };
    expect(options('SPRINT')).toEqual(['memberId', 'timeScopeType', 'sprintId']);
    expect(options('MONTH')).toEqual(['memberId', 'timeScopeType', 'month']);
    expect(options('QUARTER')).toEqual(['memberId', 'timeScopeType', 'quarter']);
    expect(options('CUSTOM')).toEqual(['memberId', 'timeScopeType', 'startDate', 'endDate']);

    component.exportExcel();
    component.exportPdf();
    component.exportSprintCsv();
    expect(excel).toHaveBeenCalledOnceWith(component.currentOptions());
    expect(pdf).toHaveBeenCalledTimes(1);
    expect(csv).toHaveBeenCalledOnceWith('s1');
    squad.load({ sprints: [] });
    component.exportSprintCsv();
    expect(csv).toHaveBeenCalledTimes(1);
  });

  it('sets date ranges from presets and previews the totals', () => {
    const component = open();
    component.applyCustomPreset(14);
    const twoWeeks = component.dateRange().start;
    component.applyThisMonthPreset();
    expect(component.dateRange().start).toMatch(/-01$/);
    component.applySprintDatesPreset();
    expect(component.dateRange().start).toMatch(/-01$/);
    squad.load({
      members: [{ id: 'm1', name: 'Anna', role: 'Developer' }],
      sprints: [SPRINT],
      workItems: [{ id: 'w1', sprintId: 's1', storyPoints: 5, status: 'Done' }, { id: 'w2', sprintId: 's1', status: 'Backlog' }],
      pullRequests: [{ id: 'p1', sprintId: 's1', totalCommentsCount: 4, actionableCommentsCount: 1 }, { id: 'p2', sprintId: 's1' }]
    });
    component.applySprintDatesPreset();
    expect([component.dateRange().start, component.dateRange().end]).toEqual(['2026-03-02', '2026-03-13']);
    expect(twoWeeks).toMatch(/^\d{4}-\d{2}-\d{2}$/);
    const preview = squad.render(ReportPreviewComponent, { preview: component.filteredPreview() }).component;
    expect([preview.totalPoints(), preview.donePoints(), preview.preview().prLogs.length, preview.totalComments(), preview.actionableComments()]).toEqual([5, 5, 2, 4, 1]);
    const standups = preview.standups();
    expect(standups.expectedDays).toBe(standups.loggedDays + standups.missedDays);
    expect(standups.complianceRate).toBe(0);
    expect(standups.missedDates.length).toBe(standups.missedDays);
  });

  it('copies the summary', fakeAsync(() => {
    const component = open();
    const write = spyOn(navigator.clipboard, 'writeText').and.resolveTo();
    component.copySummary();
    expect(write.calls.mostRecent().args[0]).toContain('### Standups');
    expect(component.copiedSummary()).toBeFalse();
    tick();
    expect(component.copiedSummary()).toBeTrue();
    tick(2500);
    expect(component.copiedSummary()).toBeFalse();

    spyOn(squad.state, 'executiveReport').and.returnValue(null);
    spyOn(component, 'filteredPreview').and.returnValue({ standupCompliance: { expectedDays: 0, loggedDays: 0, missedDays: 0, leaveDays: 0, complianceRate: 100, missedDates: [] } } as never);
    component.copySummary();
    expect(write.calls.mostRecent().args[0]).toContain('Missed on: no day');
    tick(2500);

    const warn = spyOn(console, 'warn');
    write.and.rejectWith(new Error('blocked'));
    component.copySummary();
    tick();
    expect(component.copiedSummary()).toBeFalse();
    expect(squad.error).toHaveBeenCalledTimes(1);
    expect(warn).toHaveBeenCalledTimes(1);
  }));

  it('compares two sprints', () => {
    spyOn(console, 'error');
    open().showComparison.set(true);
    const url = (left: string, right: string) => `/api/executive-reports/compare?sprintA=${left}&sprintB=${right}`;
    const compare = () => squad.render(SprintComparisonComponent).component;

    compare();
    squad.http.expectNone(request => request.url.includes('compare'));
    squad.load({ sprints: [SPRINT] });
    compare();
    squad.http.expectOne(url('s1', 's1')).flush({ metrics: [] });
    squad.load({ sprints: [SPRINT, OLD_SPRINT] });
    const component = compare();
    squad.http.expectOne(url('s2', 's1')).flush({ metrics: [], comparisonSummary: 'Better' });
    expect(component.comparison()?.comparisonSummary).toBe('Better');
    component.compare();
    squad.http.expectOne(url('s2', 's1')).flush('no', fail);
    expect(component.error()).toContain('500');
  });

  it('keeps the chosen sprint while the list of sprints is refreshed', () => {
    const component = open();
    squad.load({ sprints: [SPRINT, OLD_SPRINT] });
    component.selectedSprintId.set('s2');

    squad.load({ sprints: [{ ...SPRINT, goal: 'New goal' }, OLD_SPRINT] });

    expect(component.selectedSprintId()).toBe('s2');
  });
});
