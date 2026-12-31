import { TestBed } from '@angular/core/testing';
import { ThemeService } from '../../core/services/theme.service';
import { readReportSaved } from '../../core/utils/remembered-choices';
import { SquadHarness } from '../../testing/squad-harness.spec';
import { DeveloperReportComponent } from './developer-report.component';
import { report } from './report-data.spec';

const sprint = (number: number, startDate = `2026-0${number}-01`) => ({ id: `s${number}`, name: `Sprint ${number}`, startDate, endDate: startDate });
const loaded = () => new Promise(resolve => setTimeout(resolve, 100));

describe('Developer report screen', () => {
  let squad: SquadHarness;

  beforeEach(() => (squad = new SquadHarness()));
  afterEach(() => localStorage.clear());

  async function open(sprints = [2, 1, 3].map(number => sprint(number))) {
    squad.load({ sprints });
    const { fixture, component } = squad.render(DeveloperReportComponent);
    const answer = async (status = 200) => {
      const request = squad.http.expectOne(({ url }) => url === '/api/developer-report');
      request.flush(status === 200 ? report() : 'no', { status, statusText: 'x' });
      await fixture.whenStable();
      fixture.detectChanges();
      return request.request.params;
    };
    const button = (text: string) => [...fixture.nativeElement.querySelectorAll('button')].find((element: HTMLElement) => element.textContent!.includes(text)) as HTMLButtonElement;
    return { fixture, component, answer, button, element: fixture.nativeElement as HTMLElement };
  }

  it('covers the last six sprints that have started, until another period is chosen', async () => {
    const { component, answer, fixture } = await open([...[7, 1, 2, 3, 4, 5, 6].map(number => sprint(number)), sprint(9, '2999-01-01')]);

    let params = await answer();
    expect([params.get('fromSprintId'), params.get('toSprintId')]).toEqual(['s2', 's7']);

    component.fromField().value.set('s6');
    fixture.detectChanges();
    params = await answer();
    expect([params.get('fromSprintId'), params.get('toSprintId')]).toEqual(['s6', 's7']);
  });

  it('shows the report in a frame that grows with it and cannot run scripts', async () => {
    const { answer, element } = await open();
    await answer();
    await loaded();

    const frame = element.querySelector('iframe')!;
    expect(frame.getAttribute('sandbox')).not.toContain('allow-scripts');
    expect(frame.contentDocument!.querySelector('h1')!.textContent).toBe('Developer output: Sprint 1 to Sprint 2');
    expect(parseInt(frame.style.height)).toBeGreaterThan(600);
    expect(frame.contentDocument!.documentElement.dataset['theme']).toBe(TestBed.inject(ThemeService).theme());

    const before = parseInt(frame.style.height);
    frame.contentDocument!.querySelectorAll('details').forEach(list => (list.open = true));
    await loaded();
    expect(parseInt(frame.style.height)).toBeGreaterThan(before);
  });

  it('saves the page and the workbook, and prints', async () => {
    const { answer, button, element } = await open();
    expect(button('Save report').disabled).toBeTrue();
    await answer();
    await loaded();
    const files: string[] = [];
    const save = function (this: HTMLAnchorElement) { files.push(this.download); };
    spyOn(HTMLAnchorElement.prototype, 'click').and.callFake(save);
    spyOn(HTMLAnchorElement.prototype, 'dispatchEvent').and.callFake(function (this: HTMLAnchorElement) { files.push(this.download); return true; });
    const print = spyOn(element.querySelector('iframe')!.contentWindow!, 'print');

    button('Save report').click();
    expect(readReportSaved()).toBe('2026-03-28T10:00:00Z');
    localStorage.clear();
    button('Excel').click();
    await new Promise<void>(resolve => { const check = () => readReportSaved() ? resolve() : setTimeout(check, 20); check(); });
    button('Print').click();

    expect(files).toEqual(['Developer-report_Sprint-1-to-Sprint-2_2026-03-28.html', 'Developer-report_Sprint-1-to-Sprint-2_2026-03-28.xlsx']);
    expect(print).toHaveBeenCalled();
  });

  it('has a version without names', async () => {
    const { component, answer, element, fixture, button } = await open();
    await answer();
    component.audienceField().value.set('management');
    fixture.detectChanges();
    await loaded();
    const files: string[] = [];
    spyOn(HTMLAnchorElement.prototype, 'click').and.callFake(function (this: HTMLAnchorElement) { files.push(this.download); });

    button('Save report').click();

    expect(element.querySelector('iframe')!.contentDocument!.body.textContent).not.toContain('Anna');
    expect(files).toEqual(['Squad-results_Sprint-1-to-Sprint-2_2026-03-28.html']);
  });

  it('can be loaded again after a failure', async () => {
    spyOn(console, 'error');
    const { answer, button, element, fixture } = await open();
    await answer(500);
    expect(element.querySelector('[role=alert]')!.textContent).toContain('could not be loaded');

    button('Try again').click();
    fixture.detectChanges();
    await answer();

    expect(element.querySelector('iframe')).not.toBeNull();
  });

  it('waits for the first sprint', async () => {
    const { element, component } = await open([]);
    component.fitFrame();

    squad.http.expectNone(({ url }) => url === '/api/developer-report');
    expect(element.textContent).toContain('No sprint has started yet.');
  });
});
