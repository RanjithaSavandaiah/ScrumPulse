import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { provideStore, Store } from '@ngrx/store';
import { ActivatedRoute, Router, provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { DashboardComponent } from './dashboard.component';
import { ScrumStateService } from '../../core/services/scrum-state.service';
import { appReducers, TeamMemberActions } from '../../core/state';
import { Team } from '../../core/models/scrum.models';

describe('DashboardComponent', () => {
  let component: DashboardComponent;
  let fixture: ComponentFixture<DashboardComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [DashboardComponent],
      providers: [
        ScrumStateService,
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        provideStore(appReducers),
        {
          provide: ActivatedRoute,
          useValue: {
            fragment: of('performance'), snapshot: { queryParams: {} }
          }
        }
      ]
    }).compileComponents();

    fixture = TestBed.createComponent(DashboardComponent);
    component = fixture.componentInstance;
    TestBed.inject(ScrumStateService).isSignedIn.set(true);
    fixture.detectChanges();
  });

  it('should create the dashboard component', () => {
    expect(component).toBeTruthy();
  });

  it('should synchronize activeTab from route fragment', () => {
    expect(component.activeTab()).toBe('performance');
  });

  it('should switch tabs when signal is updated', () => {
    component.activeTab.set('standup');
    expect(component.activeTab()).toBe('standup');

    component.activeTab.set('retros');
    expect(component.activeTab()).toBe('retros');
  });

  it('should render in-page feature tabs in the tabs bar', () => {
    const tabs = fixture.nativeElement.querySelectorAll('.tab-btn');
    expect(tabs.length).toBe(14);
    const link = fixture.nativeElement.querySelector('[data-testid="dashboard-azure-devops-tab"]');
    expect(link).toBeNull();
  });

  it('should keep the address in step with the tab', () => {
    const navigate = spyOn(TestBed.inject(Router), 'navigate').and.resolveTo(true);

    for (const tab of fixture.nativeElement.querySelectorAll('.tab-btn')) {
      tab.click();
      expect(navigate.calls.mostRecent().args[1]).toEqual(jasmine.objectContaining({ fragment: component.activeTab() }));
    }

    expect(navigate).toHaveBeenCalledTimes(14);
  });

  it('should offer to join a squad instead of empty tabs when nobody is signed in', () => {
    const find = (selector: string) => fixture.nativeElement.querySelector(selector);
    const state = TestBed.inject(ScrumStateService);

    state.isSignedIn.set(null);
    fixture.detectChanges();
    expect([find('.tabs-bar'), find('app-join-squad')]).toEqual([null, null]);

    state.isSignedIn.set(false);
    fixture.detectChanges();
    expect(find('.tabs-bar')).toBeNull();
    find('app-join-squad button').click();
    fixture.detectChanges();
    expect(find('app-squad-modal')).not.toBeNull();
    find('app-squad-modal .btn-close').click();
    fixture.detectChanges();
    expect(find('app-squad-modal')).toBeNull();
  });

  it('should build the open tab again for another squad, so it does not show the figures of the one before', () => {
    const state = TestBed.inject(ScrumStateService);
    const screen = () => fixture.nativeElement.querySelector('app-team-performance');
    const show = (id: string) => {
      state.currentTeam.set({ id, name: id } as Team);
      fixture.detectChanges();
      return screen();
    };

    component.activeTab.set('team-performance');
    fixture.detectChanges();
    const opened = screen();
    expect(opened).not.toBeNull();
    const first = show('checkout');
    expect(first).withContext('the first squad does not load twice').toBe(opened);
    expect(show('checkout')).toBe(first);
    const second = show('search');
    expect(second).not.toBe(first);
    expect(show('checkout')).not.toBe(second);
  });

  it('should open the developer report only for a Scrum Master', () => {
    component.activeTab.set('developer-report');
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('Only a Scrum Master can open this report.');

    TestBed.inject(ScrumStateService).isSmAuthenticated.set(true);
    TestBed.inject(Store).dispatch(TeamMemberActions.setCurrentRole({ role: 'ScrumMaster' }));
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('app-developer-report')).not.toBeNull();
  });

  it('should show everyone\'s reviews to a Scrum Master and only their own to others', () => {
    const hasReviewsTab = () => fixture.nativeElement.textContent.includes('Monthly 1:1 Reviews');
    expect(hasReviewsTab()).toBeFalse();
    expect(fixture.nativeElement.textContent).toContain('My 1:1 Reviews');

    TestBed.inject(ScrumStateService).isSmAuthenticated.set(true);
    TestBed.inject(Store).dispatch(TeamMemberActions.setCurrentRole({ role: 'ScrumMaster' }));
    fixture.detectChanges();
    expect(hasReviewsTab()).toBeTrue();
  });
});
