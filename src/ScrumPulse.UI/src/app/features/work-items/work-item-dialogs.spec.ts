import { SquadHarness } from '../../testing/squad-harness.spec';
import { ConfigureGatesModalComponent } from './components/configure-gates-modal/configure-gates-modal.component';
import { EditSprintModalComponent } from './components/edit-sprint-modal/edit-sprint-modal.component';
import { EstimationMatrixModalComponent } from './components/estimation-matrix-modal/estimation-matrix-modal.component';
import { QualityGatesModalComponent } from './components/quality-gates-modal/quality-gates-modal.component';
import { LinkPullRequestModalComponent } from './components/link-pull-request-modal/link-pull-request-modal.component';

const long = (length: number) => 'x'.repeat(length + 1);

describe('Sprint dialog', () => {
  let squad: SquadHarness;

  beforeEach(() => (squad = new SquadHarness()));

  const sprint = { id: 's1', name: 'One', goal: 'Ship', startDate: '2026-03-02', endDate: '2026-03-13', dailyWorkingHours: 8, committedStoryPoints: 10, isActive: false };

  it('keeps an existing sprint', () => {
    const { component } = squad.render(EditSprintModalComponent, { sprint });
    let saved: object = {};
    component.save.subscribe(value => (saved = value));
    expect([component.plan().committedHours, component.calculatedWorkingDays, component.canSubmit]).toEqual([80, 10, true]);

    component.onSubmit();

    expect(saved).toEqual({ ...sprint, startDate: '2026-03-02T00:00:00.000Z', endDate: '2026-03-13T00:00:00.000Z' });
    const bare = squad.render(EditSprintModalComponent, { sprint: { id: 's2' } }).component;
    expect(bare.plan()).toEqual(jasmine.objectContaining({ name: '', goal: '', dailyWorkingHours: 8.5, committedStoryPoints: 0, isActive: true }));
    expect(bare.canSubmit).toBeFalse();
  });

  it('converts between points and hours in the chosen direction', () => {
    const { component } = squad.render(EditSprintModalComponent, { sprint });

    component.setDailyHours(6);
    expect(component.plan().committedHours).toBe(60);
    component.setTargetMode('hours');
    component.fields.committedHours().value.set(30);
    component.onRatioChange();
    expect(component.plan().committedStoryPoints).toBe(5);
    component.setDailyHours(10);
    expect(component.plan().committedStoryPoints).toBe(3);
    component.fields.dailyWorkingHours().value.set(5);
    component.onDailyHoursChange();
    expect(component.plan().committedStoryPoints).toBe(6);

    component.setTargetMode('storyPoints');
    component.fields.dailyWorkingHours().value.set(4);
    component.onDailyHoursChange();
    component.onRatioChange();
    expect(component.plan().committedHours).toBe(24);
    component.fields.dailyWorkingHours().value.set(0);
    component.onDailyHoursChange();
    expect(component.plan().committedHours).toBe(24);
    component.onSelectMatrixEstimation({ points: 8, hours: 1 });
    expect([component.plan().committedStoryPoints, component.plan().committedHours]).toEqual([8, 32]);

    component.fields.committedStoryPoints().value.set(0);
    component.onPointsChange();
    expect(component.plan().committedHours).toBe(4);
    component.fields.committedHours().value.set(0);
    component.onHoursChange();
    expect(component.plan().committedStoryPoints).toBe(1);
  });

  it('saves points worked out from hours when no points were given', () => {
    for (const [hours, points] of [[17, 2], [0, 0]]) {
      const { component } = squad.render(EditSprintModalComponent);
      let saved: { committedStoryPoints?: number; dailyWorkingHours?: number } = {};
      component.save.subscribe(value => (saved = value));
      component.plan.update(plan => ({ ...plan, name: 'New sprint', committedStoryPoints: 0, committedHours: hours }));
      component.onSubmit();
      expect(saved.committedStoryPoints).toBe(points);
      component.fields.dailyWorkingHours().value.set(0);
      component.onSubmit();
      expect(saved.dailyWorkingHours).toBe(8.5);
    }
  });

  it('moves the end date when the start passes it', () => {
    const { component } = squad.render(EditSprintModalComponent, { sprint });
    component.fields.startDate().value.set('2026-04-01');
    expect(component.isInvalidDateRange).toBeTrue();
    component.onStartDateChange();
    expect(component.plan().endDate).toBe('2026-04-15');
    component.onStartDateChange();
    expect(component.plan().endDate).toBe('2026-04-15');
    component.fields.endDate().value.set('');
    component.onStartDateChange();
    expect(component.isInvalidDateRange).toBeFalse();
  });

  it('works out capacity from the roster and approved leave', () => {
    const { component } = squad.render(EditSprintModalComponent, { sprint });
    component.autoCalculateFromCapacity();
    expect(component.capacityCalculationSummary).toContain('No active developers');

    squad.load({
      members: [{ id: 'm1', name: 'Anna', role: 'QaEngineer' }, { id: 'm2', name: 'New' }, { id: 'm9', name: 'Gone', role: 'Developer', isActive: false }],
      leaves: [
        { teamMemberId: 'm1', isApproved: true, startDate: '2026-03-02', endDate: '2026-03-02', leaveSlot: 'FirstHalf' },
        { teamMemberId: 'm1', isApproved: true, startDate: '2026-03-03', endDate: '2026-03-03' },
        { teamMemberId: 'm1', isApproved: true, startDate: '2026-03-04', endDate: '2026-03-05', totalDays: 2 },
        { teamMemberId: 'm1', isApproved: false, startDate: '2026-03-06', endDate: '2026-03-06' },
        { teamMemberId: 'm1', isApproved: true, startDate: '2026-05-01', endDate: '2026-05-01' }
      ]
    });
    expect(component.rosterDeveloperCount()).toBe(1);
    component.autoCalculateFromCapacity();
    expect(component.capacityCalculationSummary).toContain('for 1 developer from');
    expect(component.capacityCalculationSummary).toContain('80h gross - 28h leave (3.5d) = 52h net');
    expect(component.plan().committedHours).toBe(36);

    squad.load({ members: [{ id: 'm1', name: 'Anna', role: 'Developer' }, { id: 'm2', name: 'Bob', role: 'Developer' }, { id: 'm3', name: 'Eve', role: 'QaEngineer' }] });
    expect(component.rosterDeveloperCount()).toBe(2);
    component.setDailyHours(4);
    expect(component.capacityCalculationSummary).toContain('for 2 developers from');
    component.fields.dailyWorkingHours().value.set(0);
    component.onDailyHoursChange();
    expect(component.capacityCalculationSummary).toContain('@ 8.5h/day');
    component.fields.startDate().value.set('');
    component.fields.endDate().value.set('');
    component.autoCalculateFromCapacity();
    expect(component.plan().committedStoryPoints).toBeGreaterThan(0);
  });
});

describe('Quality gate dialogs', () => {
  let squad: SquadHarness;

  beforeEach(() => (squad = new SquadHarness()));

  it('records each check on the work item', () => {
    const ids = ['dor-ac', 'dor-dep', 'dor-wireframe', 'dod-tests', 'dod-review', 'dod-master', 'dod-staging'];
    const { component } = squad.render(QualityGatesModalComponent, { item: { id: 'w1', title: 'Login' } });
    expect(ids.map(id => component.isCriterionChecked(id))).toEqual([true, true, true, false, false, false, false]);

    ids.forEach(id => component.onToggleCriterion(id, true));
    component.onToggleCriterion('custom', false);
    let saved: Record<string, unknown> = {};
    component.save.subscribe(value => (saved = value as unknown as Record<string, unknown>));
    component.onSave();

    expect(saved['qualityGateResults']).toEqual({ ...Object.fromEntries(ids.map(id => [id, true])), custom: false });
    expect([saved['dodUnitTestsPassed'], saved['dodPeerReviewCompleted'], saved['dodMergedToMaster'], saved['dodStagingVerified'], saved['dorDependenciesIdentified'], saved['dorWireframeAvailable'], saved['dorAcceptanceCriteriaDefined']]).toEqual(Array(7).fill(true));
    expect(component.getDorMetCount()).toBe(3);
    expect(component.getDodMetCount()).toBe(4);
    expect(new Set([...ids, 'custom'].map(id => component.getCriterionDomId({ id } as never))).size).toBe(8);
  });

  it('starts from stored checks and the criteria of the squad', () => {
    const item = { id: 'w1', title: 'Login', qualityGateResults: { 'dor-ac': false, 'dor-dep': false, 'dor-wireframe': false, 'dod-tests': true, 'dod-review': true, 'dod-master': true, 'dod-staging': true } };
    const own = squad.render(QualityGatesModalComponent, { item, team: { id: 'A', dorCriteria: [{ id: 'dor-ac', label: 'x' }], dodCriteria: [{ id: 'dod-tests', label: 'y' }] } }).component;
    expect([own.getDorMetCount(), own.getDodMetCount(), own.dorCriteria.length, own.dodCriteria.length]).toEqual([0, 1, 1, 1]);
    expect(squad.render(QualityGatesModalComponent, { item, team: { id: 'A', dorCriteria: [], dodCriteria: [] } }).component.dodCriteria.length).toBe(5);
  });

  function configure(team: object = { id: 'A', name: 'Alpha' }) {
    return squad.render(ConfigureGatesModalComponent, { team }).component;
  }

  it('checks a new criterion before adding it', () => {
    const component = configure();
    const attempt = (label: string, notes = '') => {
      component.newCriterionLabel.set(label);
      component.newCriterionDesc.set(notes);
      component.addCriterion();
      return component.errorMessage();
    };

    expect(attempt(' ')).toContain('provide a criteria');
    expect(attempt('x')).toContain('at least 2');
    expect(attempt(long(200))).toContain('exceed 200');
    expect(attempt('Valid', long(500))).toContain('exceed 500');
    expect(attempt('Story is small', 'Two days')).toBeNull();
    component.activeGateTab.set('dod');
    expect(attempt('Docs updated')).toBeNull();

    expect(component.dorList().at(-1)).toEqual(jasmine.objectContaining({ label: 'Story is small', description: 'Two days', isRequired: true }));
    expect(component.dodList().at(-1)).toEqual(jasmine.objectContaining({ label: 'Docs updated', description: undefined }));
  });

  it('reorders criteria, keeps at least one and can restore the defaults', () => {
    const list = () => [{ id: '1', label: 'One' }, { id: '2', label: 'Two' }];
    const component = configure({ id: 'A', name: 'Alpha', dorCriteria: list(), dodCriteria: list() });
    const order = (tab: 'dor' | 'dod') => (tab === 'dor' ? component.dorList() : component.dodList()).map(item => item.id).join('');

    for (const tab of ['dor', 'dod'] as const) {
      component.moveUp(tab, 0);
      component.moveDown(tab, 1);
      expect(order(tab)).toBe('12');
      component.moveUp(tab, 1);
      expect(order(tab)).toBe('21');
      component.moveDown(tab, 0);
      expect(order(tab)).toBe('12');
      component.removeCriterion(tab, 0);
      expect(order(tab)).toBe('2');
      component.removeCriterion(tab, 0);
      expect(order(tab)).toBe('2');
      expect(component.errorMessage()).toContain('must remain');

      component.activeGateTab.set(tab);
      component.resetToDefaults();
      expect(order(tab).length).toBeGreaterThan(10);
      expect(component.errorMessage()).toBeNull();
    }

    const criterion = component.dorList()[0];
    component.toggleRequired(criterion);
    expect(criterion.isRequired).toBeFalse();
  });

  it('saves the gates, or says why it could not', () => {
    spyOn(console, 'error');
    const component = configure();
    const closed = jasmine.createSpy('closed');
    component.close.subscribe(closed);
    const dor = component.dorList();
    const dod = component.dodList();

    component.dorList.set([]);
    component.onSave();
    expect(component.errorMessage()).toContain('Definition of Ready');
    component.dorList.set(dor);
    component.dodList.set([]);
    component.onSave();
    expect(component.errorMessage()).toContain('Definition of Done');
    component.dodList.set(dod);

    component.onSave();
    squad.http.expectOne('/api/teams/A/quality-gates').flush({ error: 'Not your squad' }, { status: 403, statusText: 'Forbidden' });
    expect(component.errorMessage()).toBe('Not your squad');
    component.onSave();
    squad.http.expectOne('/api/teams/A/quality-gates').flush(null, { status: 500, statusText: 'Server Error' });
    expect(component.errorMessage()).toContain('500');
    expect(closed).not.toHaveBeenCalled();

    component.onSave();
    squad.http.expectOne('/api/teams/A/quality-gates').flush({ id: 'A', name: 'Alpha' });
    expect(closed).toHaveBeenCalled();
    expect(squad.success).toHaveBeenCalled();
  });
});

describe('Pull request dialog', () => {
  const open = async () => {
    const { fixture, component } = new SquadHarness().render(LinkPullRequestModalComponent, { item: { key: 'SP-1' } });
    await fixture.whenStable();
    const saved: object[] = [];
    component.save.subscribe(value => saved.push(value));
    const page = fixture.nativeElement as HTMLElement;
    const type = async (selector: string, value: string) => {
      const input = page.querySelector(selector) as HTMLInputElement;
      input.value = value;
      input.dispatchEvent(new Event('input'));
      fixture.detectChanges();
      await fixture.whenStable();
    };
    const submit = () => {
      (page.querySelector('button[type=submit]') as HTMLButtonElement).click();
      fixture.detectChanges();
      return page.querySelector('[role=alert]')?.textContent?.trim();
    };
    return { page, saved, type, submit };
  };

  for (const [link, number] of [
    ['https://github.com/org/repo/pull/42', '#42'],
    ['https://gitlab.com/org/repo/-/merge_requests/8', '#8'],
    ['https://bitbucket.org/org/repo/pull-requests/15', '#15'],
    ['https://dev.azure.com/org/project/_git/repo/pullrequest/101', '#101']
  ]) {
    it(`reads ${number} from ${new URL(link).hostname}`, async () => {
      const { page, saved, type, submit } = await open();
      await type('#prUrlInput', link);
      expect((page.querySelector('#prNumberInput') as HTMLInputElement).value).toBe(number);
      submit();
      expect(saved).toEqual([{ prNumber: number, prUrl: link }]);
    });
  }

  it('needs a full link and a number', async () => {
    const { saved, type, submit } = await open();
    expect(submit()).toContain('full link');
    await type('#prUrlInput', 'javascript:alert(1)');
    expect(submit()).toContain('full link');
    await type('#prUrlInput', 'https://git.example.com/changes/abc');
    expect(submit()).toContain('number');
    expect(saved).toEqual([]);
    await type('#prNumberInput', ' abc ');
    submit();
    expect(saved).toEqual([{ prNumber: 'abc', prUrl: 'https://git.example.com/changes/abc' }]);
  });
});

describe('Estimation guide', () => {
  let squad: SquadHarness;

  beforeEach(() => (squad = new SquadHarness()));

  it('suggests points for hours', () => {
    const { component } = squad.render(EstimationMatrixModalComponent, { initialHours: 6 });
    const points = (hours: number) => {
      component.inputHours.set(hours);
      return component.calculatedPointFromHours.points;
    };

    expect([0, 1, 4, 8, 16, 24, 40, 41, NaN].map(points)).toEqual([0, 0, 1, 2, 3, 5, 8, 13, 0]);
  });

  it('suggests hours for points', () => {
    const { component } = squad.render(EstimationMatrixModalComponent, { initialPoints: 5 });
    const hours = (points: number) => {
      component.selectedPoint = points;
      return component.calculatedHoursFromPoint.average;
    };

    expect(component.calculatorMode).toBe('pointsToHours');
    expect([0, 1, 5, 13, 99].map(hours)).toEqual([0.5, 2.5, 20, 48, 12]);
  });

  it('hands back the estimate and closes', () => {
    const chosen: object[] = [];
    const closed = jasmine.createSpy('closed');
    for (const inputs of [{ initialHours: 6 }, { initialPoints: 8 }]) {
      const { component } = squad.render(EstimationMatrixModalComponent, inputs);
      component.selectEstimation.subscribe(value => chosen.push(value));
      component.close.subscribe(closed);
      component.applyToItem();
    }

    expect(chosen).toEqual([{ points: 2, hours: 6 }, { points: 8, hours: 32 }]);
    expect(closed).toHaveBeenCalledTimes(2);
  });

  it('takes the working day from the caller, then the sprint, then the default', () => {
    const benchmark = (dailyWorkingHours: number | null) => squad.render(EstimationMatrixModalComponent, { dailyWorkingHours }).component;

    expect(benchmark(6).conversionRatio).toBe(6);
    expect(benchmark(null).benchmarkHoursFormatted).toBe('8.5');
    squad.load({ sprints: [{ id: 's1', name: 'One', isActive: true, dailyWorkingHours: 7 }] });
    expect(benchmark(0).benchmarkHours).toBe(7);
  });
});
