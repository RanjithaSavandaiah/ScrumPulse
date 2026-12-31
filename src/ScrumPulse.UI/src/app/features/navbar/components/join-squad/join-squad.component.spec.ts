import { TestBed } from '@angular/core/testing';
import { ActivatedRoute } from '@angular/router';
import { SquadHarness } from '../../../../testing/squad-harness.spec';
import { rememberSquadId } from '../../../../core/utils/remembered-choices';
import { JoinSquadComponent } from './join-squad.component';

let squad: SquadHarness;

describe('JoinSquadComponent', () => {
  beforeEach(() => (squad = new SquadHarness()));
  afterEach(() => localStorage.clear());

  const page = (signIn?: string): HTMLElement => {
    TestBed.inject(ActivatedRoute).snapshot.queryParams = signIn ? { signIn } : {};
    return squad.render(JoinSquadComponent).fixture.nativeElement;
  };
  const session = (answer: object) => {
    squad.state.checkSession();
    squad.http.expectOne('/api/auth/session').flush(answer);
  };

  it('offers only the join code when company accounts are not set up', () => {
    session({ isAuthenticated: false });
    expect(page().textContent).not.toContain('Sign in with');
  });

  it('offers the company account, for the squad that was open last', () => {
    session({ isAuthenticated: false, companySignInName: 'Avengers account' });
    const link = () => page().querySelector('a.btn-primary')!;
    expect([link().textContent, link().getAttribute('href')]).toEqual(['Sign in with your Avengers account', '/api/auth/sso']);
    rememberSquadId('A 1');
    expect(link().getAttribute('href')).toBe('/api/auth/sso?team=A%201');
  });

  it('says why somebody came back without being signed in', () => {
    expect(page('failed').querySelector('[role=alert]')?.textContent).toContain('did not work');
    expect(page('not-on-roster').querySelector('[role=alert]')?.textContent).toContain('team roster');
    expect(page('<b>x</b>').querySelector('[role=alert]')).toBeNull();
  });

  it('needs no PIN when the company says somebody is a Scrum Master', () => {
    session({ isAuthenticated: true, isCompanyAccount: true, role: 'Developer' });
    expect(squad.state.isScrumMaster()).toBeFalse();
    session({ isAuthenticated: true, isCompanyAccount: false, role: 'ScrumMaster' });
    expect(squad.state.isScrumMaster()).toBeFalse();
    session({ isAuthenticated: true, isCompanyAccount: true, role: 'ScrumMaster' });
    expect(squad.state.isScrumMaster()).toBeTrue();
  });
});
