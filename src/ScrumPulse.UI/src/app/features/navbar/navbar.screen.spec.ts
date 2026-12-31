import { of, throwError } from 'rxjs';
import { fakeAsync, tick } from '@angular/core/testing';
import { SquadHarness } from '../../testing/squad-harness.spec';
import { select } from '../../testing/squad-data.spec';
import { SquadModalComponent } from './components/squad-modal/squad-modal.component';
import { SmPinModalComponent } from '../../core/components/sm-pin-modal/sm-pin-modal.component';
import { NavbarComponent } from './navbar.component';

let squad: SquadHarness;

describe('NavbarComponent', () => {
  beforeEach(() => (squad = new SquadHarness()));
  afterEach(() => localStorage.clear());

  const navbar = () => squad.render(NavbarComponent).component;

  it('asks for the PIN before switching to Scrum Master', () => {
    const component = navbar();
    const event = select('ScrumMaster');
    component.onRoleChange(event);
    expect([component.showPinModal(), (event.target as HTMLSelectElement).value, squad.state.currentRole()]).toEqual([true, 'Developer', 'Developer']);
    component.onPinCancelled();
    expect(component.showPinModal()).toBeFalse();
    component.openSmAuth();
    component.onPinAuthenticated();
    expect(component.showPinModal()).toBeFalse();

    squad.state.isSmAuthenticated.set(true);
    component.onRoleChange(event);
    component.onRoleChange(select('ScrumMaster'));
    expect(squad.state.currentRole()).toBe('ScrumMaster');
    component.lockSm();
    expect(squad.state.isSmAuthenticated()).toBeFalse();
    const wasDark = component.isDark();
    component.toggleTheme();
    expect(component.isDark()).toBe(!wasDark);
    component.toggleTheme();
  });

  it('shows the open squad, even when it is known before the list of squads is drawn', () => {
    squad.inSquad('A', 'Alpha');
    const { fixture } = squad.render(NavbarComponent);
    const chosen = () => {
      fixture.detectChanges();
      return (fixture.nativeElement.querySelector('#squadSelect') as HTMLSelectElement).selectedOptions[0].text;
    };

    expect(chosen()).toBe('Alpha');
    squad.state.currentTeam.set(null);
    expect(chosen()).toBe('All Squads (Default)');
  });

  it('switches squads and opens the join dialog', () => {
    squad.inSquad('A');
    const component = navbar();
    const choose = spyOn(squad.state, 'selectTeam');
    spyOn(squad.state, 'switchTeam').and.callFake(team => {
      squad.state.selectTeam(team);
      return of(team);
    });
    component.onSquadChange(select('A'));
    component.onSquadChange(select('gone'));
    component.onSquadChange(select(''));
    expect(choose.calls.allArgs()).toEqual([[{ id: 'A', name: 'Squad' } as never], [null]]);

    const event = select('__join__');
    component.onSquadChange(event);
    expect([(event.target as HTMLSelectElement).value, component.squadModalTab()]).toEqual(['A', 'join']);
    squad.state.currentTeam.set(null);
    component.onSquadChange(event);
    component.openSquadModal('create');
    expect(component.squadModalTab()).toBe('join');
    squad.asScrumMaster();
    component.openSquadModal();
    expect(component.squadModalTab()).toBe('create');
  });

  it('asks for the join code of a squad the session may not open', () => {
    squad.inSquad('A');
    squad.state.teams.update(teams => [...teams, { id: 'B', name: 'Beta' } as never]);
    spyOn(squad.state, 'switchTeam').and.returnValue(throwError(() => new Error('Enter the join code of Beta to open it.')));
    const component = navbar();
    const event = select('B');
    for (const [current, shown] of [[squad.state.currentTeam(), 'A'], [null, '']] as const) {
      squad.state.currentTeam.set(current);
      component.onSquadChange(event);
      expect([(event.target as HTMLSelectElement).value, component.squadModalTab(), component.squadModalReason()]).toEqual([shown, 'join', 'Enter the join code of Beta to open it.']);
    }
  });

  it('checks a new squad before creating it', () => {
    spyOn(console, 'error');
    const { component } = squad.render(SquadModalComponent);
    const closed = jasmine.createSpy('closed');
    component.closed.subscribe(closed);
    const attempt = (name: string, description = '') => {
      component.squad.set({ name, description });
      component.create();
      return component.error();
    };

    expect(attempt('Rockets')).toContain('Only authenticated');
    squad.asScrumMaster();
    expect([attempt(' '), attempt('x'), attempt('x'.repeat(101)), attempt('Rockets', 'x'.repeat(301))].map(error => /mandatory|at least 2|exceed 100|exceed 300/.test(error!))).toEqual([true, true, true, true]);
    for (const [body, expected] of [[{ error: 'Name taken' }, 'Name taken'], [null, '409']] as const) {
      attempt('Rockets');
      component.create();
      squad.http.expectOne('/api/teams').flush(body, { status: 409, statusText: 'Conflict' });
      expect(component.error()).toContain(expected);
    }
    attempt('Rockets');
    squad.http.expectOne('/api/teams').flush({ id: 'R', name: 'Rockets' });
    squad.http.expectOne('/api/auth/session').flush({ isAuthenticated: false });
    expect(closed).toHaveBeenCalledTimes(1);
    expect(squad.success).toHaveBeenCalledTimes(1);
  });

  it('checks the code and name before joining', () => {
    spyOn(console, 'error');
    const { component } = squad.render(SquadModalComponent);
    const attempt = (code: string, name = 'Anna') => {
      component.invitation.set({ joinCode: code, displayName: name });
      component.join();
      return component.error();
    };

    expect(attempt(' ')).toContain('mandatory');
    expect(attempt('x'.repeat(21))).toContain('exceed 20');
    expect(attempt('CODE', 'A')).toContain('between 2 and 60');
    expect(attempt('CODE', 'x'.repeat(61))).toContain('between 2 and 60');
    attempt('CODE');
    component.join();
    squad.http.expectOne('/api/auth/join').flush('no', { status: 401, statusText: 'Unauthorized' });
    expect(component.error()).toContain('401');
    attempt(' code ');
    const request = squad.http.expectOne('/api/auth/join');
    expect(request.request.body).toEqual({ joinCode: 'CODE', displayName: 'Anna' });
    request.flush({ teamId: 'A' });
    squad.http.expectOne('/api/teams').flush([{ id: 'A', name: 'Alpha' }]);
    expect(squad.success).toHaveBeenCalledTimes(1);
  });

  it('copies the join code', fakeAsync(() => {
    const warn = spyOn(console, 'warn');
    const { component } = squad.render(SquadModalComponent);
    const write = spyOn(navigator.clipboard, 'writeText').and.resolveTo();
    component.copyJoinCode('CODE');
    tick();
    expect(component.isCopied()).toBeTrue();
    tick(2000);
    expect(component.isCopied()).toBeFalse();

    write.and.rejectWith(new Error('blocked'));
    component.copyJoinCode('CODE');
    tick();
    expect([component.isCopied(), component.error()]).toEqual([false, 'The code could not be copied. Select it and copy it by hand.']);
    expect(warn).toHaveBeenCalledTimes(1);
  }));
});

describe('SmPinModalComponent', () => {
  beforeEach(() => (squad = new SquadHarness()));
  afterEach(() => localStorage.clear());

  const press = (key: string) => window.dispatchEvent(new KeyboardEvent('keydown', { key }));
  const URL = '/api/auth/verify-pin';

  it('accepts four digits from the keyboard and submits them', fakeAsync(() => {
    const { component } = squad.render(SmPinModalComponent);
    const unlocked = jasmine.createSpy('unlocked');
    component.authenticated.subscribe(unlocked);
    tick(100);

    ['1', '2', 'Backspace', '2', 'x', '3', '4', '5'].forEach(press);
    expect(component.pin()).toBe('1234');
    component.appendDigit(9);
    tick(120);
    const request = squad.http.expectOne(URL);
    expect(request.request.body).toEqual({ pin: '1234' });

    press('Escape');
    component.appendDigit(1);
    component.backspace();
    component.clear();
    component.submitPin();
    component.onCancel();
    component.focusInput();
    expect(component.pin()).toBe('1234');
    request.flush({ success: true });
    expect(unlocked).toHaveBeenCalledTimes(1);
  }));

  it('clears a wrong PIN and says so', fakeAsync(() => {
    spyOn(console, 'error');
    const { component } = squad.render(SmPinModalComponent);
    tick(100);
    press('Enter');
    expect(component.errorMessage()).toContain('4-digit');
    expect(component.isShaking()).toBeTrue();
    tick(500);
    expect(component.isShaking()).toBeFalse();
    component.backspace();

    [0, 0, 0, 0].forEach(digit => component.appendDigit(digit));
    tick(120);
    squad.http.expectOne(URL).flush({ success: false });
    expect([component.pin(), component.errorMessage()]).toEqual(['', 'That PIN is not correct.']);
    tick(500);

    component.onTyped('12345');
    component.onTyped('1234');
    tick(120);
    squad.http.expectOne(URL).flush(null, { status: 429, statusText: 'Too Many Requests' });
    expect([component.pin(), component.errorMessage()]).toEqual(['1234', 'HTTP 429: Too Many Requests']);
    tick(500);
    component.pin.set('12');
    component.clear();
    expect(component.pin()).toBe('');
    const cancelled = jasmine.createSpy('cancelled');
    component.cancelled.subscribe(cancelled);
    press('Escape');
    expect(cancelled).toHaveBeenCalled();
  }));
});
