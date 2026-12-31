import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { provideStore } from '@ngrx/store';
import { provideRouter } from '@angular/router';
import { NavbarComponent } from './navbar.component';
import { ScrumStateService } from '../../core/services/scrum-state.service';
import { appReducers } from '../../core/state';

describe('NavbarComponent', () => {
  let component: NavbarComponent;
  let fixture: ComponentFixture<NavbarComponent>;
  let stateService: ScrumStateService;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [NavbarComponent],
      providers: [
        ScrumStateService,
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        provideStore(appReducers)
      ]
    }).compileComponents();

    fixture = TestBed.createComponent(NavbarComponent);
    component = fixture.componentInstance;
    stateService = TestBed.inject(ScrumStateService);
    fixture.detectChanges();
  });

  it('should create the navbar component', () => {
    expect(component).toBeTruthy();
  });

  it('should toggle theme attribute on html element', () => {
    const initialTheme = component.isDark();
    component.toggleTheme();
    expect(component.isDark()).toBe(!initialTheme);
    expect(document.documentElement.getAttribute('data-theme')).toBe(component.isDark() ? 'dark' : 'light');
  });

  it('should prompt PIN modal when switching to ScrumMaster role without authentication', () => {
    spyOn(stateService, 'isSmAuthenticated').and.returnValue(false);

    const mockSelect = { value: 'ScrumMaster' } as HTMLSelectElement;
    const mockEvent = { target: mockSelect } as unknown as Event;

    component.onRoleChange(mockEvent);
    expect(component.showPinModal()).toBeTrue();
  });

  it('should allow role switch to Developer directly', () => {
    spyOn(stateService, 'setCurrentRole');

    const mockSelect = { value: 'Developer' } as HTMLSelectElement;
    const mockEvent = { target: mockSelect } as unknown as Event;

    component.onRoleChange(mockEvent);
    expect(stateService.setCurrentRole).toHaveBeenCalledWith('Developer');
    expect(component.showPinModal()).toBeFalse();
  });

  it('should manage squad modal state and tabs', () => {
    component.openSquadModal('join');
    expect(component.showSquadModal()).toBeTrue();
    expect(component.squadModalTab()).toBe('join');

    fixture.detectChanges();
    fixture.nativeElement.querySelector('app-squad-modal .btn-close').click();
    expect(component.showSquadModal()).toBeFalse();
  });

  it('should render Azure DevOps navigation button with link to board connection', () => {
    const link = fixture.nativeElement.querySelector('[data-testid="nav-azure-btn"]') as HTMLAnchorElement;
    expect(link).toBeTruthy();
    expect(link.getAttribute('routerLink')).toBe('/app/board-connection');
    expect(link.textContent).toContain('Azure DevOps');
  });

  it('should lock SM session', () => {
    spyOn(stateService, 'lockSmSession');
    component.lockSm();
    expect(stateService.lockSmSession).toHaveBeenCalled();
  });
});
