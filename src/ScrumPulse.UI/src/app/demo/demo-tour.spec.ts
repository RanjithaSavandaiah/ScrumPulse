import { ComponentFixture, DeferBlockState, TestBed } from '@angular/core/testing';
import { NavigationEnd, Router } from '@angular/router';
import { Subject } from 'rxjs';
import { DEMO } from '../testing/demo-session.spec';
import { SquadHarness } from '../testing/squad-harness.spec';
import { DemoBannerComponent } from './demo-banner.component';
import { DemoEntryComponent } from './demo-entry.component';
import { DemoModeService } from './demo-mode.service';
import { DEMO_SCENARIOS } from './demo-scenarios';
import { DemoTourComponent } from './demo-tour.component';

let squad: SquadHarness;
let navigate: jasmine.Spy;

const page = (fixture: ComponentFixture<unknown>) => fixture.nativeElement as HTMLElement;
const button = (fixture: ComponentFixture<unknown>, text: string) => [...page(fixture).querySelectorAll('button')].find(candidate => candidate.textContent!.includes(text))!;
const press = (fixture: ComponentFixture<unknown>, text: string) => {
  button(fixture, text).click();
  fixture.detectChanges();
};

describe('Demo screens', () => {
  beforeEach(() => {
    sessionStorage.clear();
    squad = new SquadHarness();
    navigate = spyOn(TestBed.inject(Router), 'navigate').and.resolveTo(true);
  });

  afterEach(() => sessionStorage.clear());

  it('opens the application when the copy is ready, and offers another try when it is not', () => {
    spyOn(console, 'error');
    const { fixture } = squad.render(DemoEntryComponent, { ended: 'true' });
    expect(page(fixture).textContent).toContain('starts again');
    squad.http.expectOne('/api/demo').flush(null, { status: 429, statusText: 'Too many' });
    fixture.detectChanges();
    expect(page(fixture).querySelector('[role=alert]')).not.toBeNull();

    press(fixture, 'Try again');
    squad.http.expectOne('/api/demo').flush(DEMO);
    expect(navigate).toHaveBeenCalledOnceWith(['/app'], { replaceUrl: true });
  });

  it('says that data is made up on the pages of the application only', async () => {
    TestBed.inject(DemoModeService).open(DEMO);
    const { fixture } = squad.render(DemoBannerComponent);
    const isShownOn = async (url: string) => {
      (TestBed.inject(Router).events as Subject<unknown>).next(new NavigationEnd(1, url, url));
      fixture.detectChanges();
      // It is loaded when it is needed for the first time.
      for (const block of await fixture.getDeferBlocks()) if (/^\/app/.test(url)) await block.render(DeferBlockState.Complete);
      fixture.detectChanges();
      return page(fixture).querySelector('.demo-banner') !== null;
    };

    expect([await isShownOn('/'), await isShownOn('/app?tab=a#kudos'), await isShownOn('/app/board-connection'), await isShownOn('/blog')]).toEqual([false, true, true, false]);
    await isShownOn('/app');
    TestBed.inject(DemoModeService).end();
    fixture.detectChanges();
    expect(page(fixture).querySelector('.demo-banner')).toBeNull();
  });

  describe('tour', () => {
    const TEAMS = [{ id: 'c', name: 'Checkout Squad' }, { id: 's', name: 'Search Squad' }];
    let fixture: ComponentFixture<DemoTourComponent>;

    beforeEach(() => {
      TestBed.inject(DemoModeService).open(DEMO);
      TestBed.tick();
      squad.http.match('/api/auth/session');
      squad.asScrumMaster();
      squad.state.teams.set(TEAMS as never);
      squad.state.currentTeam.set(TEAMS[0] as never);
      ({ fixture } = squad.render(DemoTourComponent));
    });

    const choose = (title: string) => {
      press(fixture, 'What to look at');
      press(fixture, title);
    };
    const step = () => page(fixture).querySelector('.demo-step h2')?.textContent;

    it('leads from one scenario to the next', () => {
      choose(DEMO_SCENARIOS[0].title);
      expect(step()).toBe(`1 of ${DEMO_SCENARIOS.length}: ${DEMO_SCENARIOS[0].title}`);
      expect(page(fixture).querySelector('[role=dialog]')).toBeNull();
      expect(button(fixture, 'Back').disabled).toBeTrue();
      press(fixture, 'Next');
      press(fixture, 'Next');
      expect(navigate.calls.mostRecent().args).toEqual([['/app'], { fragment: 'lifecycle' }]);
      press(fixture, 'Back');
      expect(step()).toContain('2 of');
      press(fixture, 'End tour');
      expect(step()).toBeUndefined();
    });

    it('opens the squad, the role and the page a scenario needs', () => {
      choose('A squad where all goes well');
      squad.http.expectOne('/api/auth/session').flush({ isAuthenticated: true, teamId: 'c', role: 'ScrumMaster' });
      squad.http.expectOne('/api/auth/squad/s').flush({});
      expect(squad.state.currentTeam()?.name).toBe('Search Squad');

      squad.state.currentTeam.set(TEAMS[0] as never);
      choose('What Spider-Man sees himself');
      expect(squad.state.isScrumMaster()).toBeFalse();
      choose('A board as it is in real life');
      expect(squad.state.isScrumMaster()).toBeTrue();
      expect(navigate.calls.mostRecent().args[0]).toEqual(['/app/board-connection']);

      squad.state.lockSmSession();
      choose('Reports for management');
      squad.http.expectOne('/api/auth/verify-pin').flush({ success: true });
      expect(squad.state.isScrumMaster()).toBeTrue();
      expect(navigate.calls.mostRecent().args[1]).toEqual({ fragment: 'executive' });
    });

    it('can be left and started over', () => {
      press(fixture, 'Start over');
      expect(navigate).toHaveBeenCalledWith(['/demo']);
      press(fixture, 'What to look at');
      press(fixture, 'Close');
      press(fixture, 'What to look at');
      page(fixture).querySelector<HTMLElement>('.modal-backdrop')!.click();
      fixture.detectChanges();
      expect(page(fixture).querySelector('[role=dialog]')).toBeNull();
      press(fixture, 'Exit demo');
      expect(navigate).toHaveBeenCalledWith(['/']);
      expect(TestBed.inject(DemoModeService).isActive()).toBeFalse();
    });
  });
});
