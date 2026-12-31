import { TestBed } from '@angular/core/testing';
import { DemoModeService } from '../../demo/demo-mode.service';
import { DEMO } from '../../testing/demo-session.spec';
import { SquadHarness } from '../../testing/squad-harness.spec';
import { ANNA, BOB, EVE, SPRINT, ids } from '../../testing/squad-data.spec';
import { LogPullRequestModalComponent } from './components/log-pull-request-modal/log-pull-request-modal.component';
import { ImportPullRequestsModalComponent } from './components/import-pull-requests-modal/import-pull-requests-modal.component';
import { PrMetricsComponent } from './pr-metrics.component';

let squad: SquadHarness;

describe('PrMetricsComponent', () => {
  beforeEach(() => (squad = new SquadHarness()));
  afterEach(() => localStorage.clear());

  it('filters logs and measures each developer', () => {
    squad.load({
      members: [ANNA, { ...BOB, avatar: 'BB' }, EVE],
      pullRequests: [
        { id: 'p1', authorId: 'm1', sprintId: 's1', totalCommentsCount: 4, actionableCommentsCount: 1 },
        { id: 'p2', authorId: 'm1', sprintId: 's2', totalCommentsCount: 1, actionableCommentsCount: 1 },
        { id: 'p3', authorId: 'm9', sprintId: 's1', totalCommentsCount: 9, actionableCommentsCount: 9 },
        { id: 'p4', totalCommentsCount: 0, actionableCommentsCount: 0 }
      ]
    });
    const { component } = squad.render(PrMetricsComponent);
    expect(component.totalPrs()).toBe(4);

    squad.inSquad('A');
    expect([component.totalPrs(), component.totalComments(), component.totalActionableComments(), component.overallActionabilityRate()]).toEqual([2, 5, 2, 40]);
    component.selectedSprintId.set('s1');
    component.selectedDeveloperId.set('m1');
    expect(ids(component.filteredPrLogs())).toEqual(['p1']);
    expect(component.developerMetrics().map(metric => [metric.developerName, metric.developerAvatar, metric.totalPrsCreated, metric.actionabilityRatePercentage, metric.avgCommentsPerPr])).toEqual([['Anna', 'AN', 1, 25, 4], ['Bob', 'BB', 0, 0, 0]]);
    component.selectedDeveloperId.set('m2');
    expect(component.overallActionabilityRate()).toBe(0);
  });

  it('logs a pull request only when it has a number, a title and an author', () => {
    const { component: page } = squad.render(PrMetricsComponent);
    const create = spyOn(squad.state, 'createPullRequestLog');
    const open = () => {
      const { component } = squad.render(LogPullRequestModalComponent, { members: page.possibleAuthors(), defaultSprintId: squad.state.activeSprint()?.id ?? '' });
      component.save.subscribe(log => page.onSavePrLog(log));
      return component;
    };
    const withoutPeople = open();
    expect(withoutPeople.pullRequest().authorId).toBe('');
    withoutPeople.onSubmit();
    expect(create).not.toHaveBeenCalled();

    squad.load({ members: [BOB, ANNA], sprints: [SPRINT] });
    const dialog = open();
    dialog.pullRequest.update(pullRequest => ({ ...pullRequest, prTitle: ' Fix ', totalCommentsCount: 2, actionableCommentsCount: 5 }));
    dialog.onSubmit();
    expect(create).not.toHaveBeenCalled();
    dialog.fields.prNumber().value.set(' #6 ');
    dialog.onSubmit();
    expect(create).toHaveBeenCalledOnceWith(jasmine.objectContaining({ prTitle: 'Fix', prNumber: '#6', authorId: 'm2', sprintId: 's1', workItemId: null, actionableCommentsCount: 2 }));

    page.showLogPrModal.set(true);
    const emptied = open();
    emptied.pullRequest.update(pullRequest => ({ ...pullRequest, prTitle: 'Fix', sprintId: '', prNumber: '#7', totalCommentsCount: null as never, actionableCommentsCount: null as never }));
    emptied.onSubmit();
    expect(create.calls.mostRecent().args[0]).toEqual(jasmine.objectContaining({ sprintId: null, prNumber: '#7', totalCommentsCount: 0, actionableCommentsCount: 0 }));
    expect(page.showLogPrModal()).toBeFalse();
  });

  it('asks before removing a record, and colours each status differently', () => {
    const { component } = squad.render(PrMetricsComponent);
    const remove = spyOn(squad.state, 'deletePullRequestLog');
    component.onConfirmDeletePr();
    expect(remove).not.toHaveBeenCalled();
    component.prToDelete.set({ id: 'p1' } as never);
    component.onConfirmDeletePr();
    expect(component.prToDelete()).toBeNull();
    expect(remove).toHaveBeenCalledOnceWith('p1');
    expect(new Set(['Merged', 'Approved', 'ChangesRequested', ''].map(status => component.getReviewStatusColor(status))).size).toBe(4);
  });

  it('reports the result or the reason after a sync and an import', async () => {
    spyOn(console, 'error');
    const { component } = squad.render(PrMetricsComponent);
    const sync = (body: object | null, status = 200) => {
      component.onSyncAzureDevopsPrs();
      squad.http.expectOne('/api/pullrequests/sync').flush(body, { status, statusText: status === 200 ? 'OK' : 'Error' });
      expect(component.isSyncingPrs()).toBeFalse();
    };

    sync({ importedCount: 2, unmatchedAuthors: [], warnings: [] });
    expect(component.syncResultBanner()?.importedCount).toBe(2);
    sync({ detail: 'No board' }, 409);
    expect(component.syncErrorMessage()).toBe('No board');
    sync({ message: 'Denied' }, 403);
    expect(component.syncErrorMessage()).toBe('Denied');
    sync(null, 500);
    expect(component.syncErrorMessage()).toContain('500');

    component.openImportPrModal();
    const { component: dialog, fixture } = squad.render(ImportPullRequestsModalComponent);
    const confirm = () => (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('[data-testid="confirm-import-pr-csv-btn"]')!;
    let sent!: File;
    dialog.upload.subscribe(file => component.onImportCsv(sent = file));
    dialog.onFileSelected({ target: { files: [] } } as never);
    expect(dialog.selectedFile()).toBeNull();
    expect(confirm().disabled).toBeTrue();
    dialog.onFileSelected({ target: { files: [new File(['PR,Title,Author\n5,Contoso,Eve\n'], 'prs.csv')] } } as never);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    for (const [body, status] of [[{ detail: 'Bad file' }, 400], [null, 500], [{ importedCount: 1, unmatchedAuthors: [], warnings: [] }, 200]] as const) {
      confirm().click();
      squad.http.expectOne('/api/pullrequests/import').flush(body, { status, statusText: status === 200 ? 'OK' : 'Error' });
      expect([component.isImportingCsv(), component.showImportPrModal()]).toEqual([false, status !== 200]);
    }
    expect(await sent.text()).toBe('"PR Number","Title","Author"\n"5","Pull request 5","E."');
    expect(component.syncResultBanner()?.importedCount).toBe(1);
    component.dismissBanner();
    expect([component.syncResultBanner(), component.syncErrorMessage()]).toEqual([null, null]);
  });

  it('names the columns an import needs, with an example to download', async () => {
    const { fixture } = squad.render(ImportPullRequestsModalComponent);
    const help = fixture.nativeElement.querySelector('[data-testid=import-columns]') as HTMLElement;
    const buttons = [...help.querySelectorAll('button')];
    expect([...help.querySelectorAll('tr')].filter(row => row.textContent!.includes('Required')).map(row => row.textContent)).toEqual([jasmine.stringContaining('Author')]);
    expect(buttons.length).withContext('the example is only used directly in the demo').toBe(1);

    let sample!: Blob;
    spyOn(URL, 'createObjectURL').and.callFake(object => { sample = object as Blob; return 'blob:sample'; });
    const save = spyOn(HTMLAnchorElement.prototype, 'click');
    buttons[0].click();
    expect(save).toHaveBeenCalledTimes(1);
    expect((await sample.text()).split('\n')[0]).toContain('"PR Number","Title","Author"');
  });

  it('takes the example in the demo', () => {
    TestBed.inject(DemoModeService).open(DEMO);
    const { component, fixture } = squad.render(ImportPullRequestsModalComponent);
    const use = [...(fixture.nativeElement as HTMLElement).querySelectorAll('button')].find(({ textContent }) => textContent!.includes('Use the example'))!;
    use.click();
    expect(component.selectedFile()?.name).toBe('example-pull-requests.csv');
    TestBed.inject(DemoModeService).end();
  });
});
