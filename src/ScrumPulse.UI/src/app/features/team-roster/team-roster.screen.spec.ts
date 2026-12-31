import { SquadHarness } from '../../testing/squad-harness.spec';
import { ANNA, BOB, EVE, ids } from '../../testing/squad-data.spec';
import { AddMemberModalComponent } from './components/add-member-modal/add-member-modal.component';
import { TeamRosterComponent } from './team-roster.component';

let squad: SquadHarness;

describe('TeamRosterComponent', () => {
  beforeEach(() => (squad = new SquadHarness()));
  afterEach(() => localStorage.clear());

  const roster = () => squad.render(TeamRosterComponent).component;

  it('validates and adds a member', () => {
    squad.inSquad('A');
    const page = roster();
    const create = spyOn(squad.state, 'createTeamMember');
    const attempt = (name: string) => {
      const { component } = squad.render(AddMemberModalComponent);
      component.save.subscribe(member => page.onSaveMember(member));
      component.fields.name().value.set(name);
      component.onSubmit();
      return component.validationError();
    };

    expect(attempt(' ')).toContain('mandatory');
    expect(attempt('A')).toContain('at least 2');
    expect(attempt('x'.repeat(101))).toContain('exceed 100');
    expect(create).not.toHaveBeenCalled();
    expect(attempt(' Anna  Berg ')).toBeNull();
    expect(create.calls.mostRecent().args[0]).toEqual(jasmine.objectContaining({ email: 'anna.berg@scrumpulse.io', avatar: 'AB', role: 'Developer', teamId: 'A' }));

    squad.state.currentTeam.set(null);
    attempt('Anna Berg');
    expect(create.calls.mostRecent().args[0]).toEqual(jasmine.objectContaining({ teamId: undefined }));
    expect(create).toHaveBeenCalledTimes(2);
  });

  it('changes the location and email of a member, and keeps the rest', () => {
    squad.inSquad('A');
    const page = roster();
    const update = spyOn(squad.state, 'updateTeamMember');
    const person = { ...ANNA, email: 'anna@example.com', location: 'Offshore', timeZone: 'UTC', activeWipLimit: 5 };
    page.memberToEdit.set(person as never);
    const { component } = squad.render(AddMemberModalComponent, { person, locations: ['Offshore'] });
    component.save.subscribe(member => page.onSaveMember(member));
    expect(component.member()).toEqual({ name: 'Anna (Dev)', role: 'Developer', email: 'anna@example.com', location: 'Offshore' });

    component.fields.location().value.set(' ');
    component.onSubmit();
    expect(component.validationError()).toContain('Location is mandatory');
    component.fields.location().value.set(' Pune ');
    component.fields.email().value.set('nobody');
    component.onSubmit();
    expect(component.validationError()).toContain('full email address');
    expect(update).not.toHaveBeenCalled();

    component.fields.email().value.set('anna.berg@example.com');
    component.onSubmit();
    expect(update).toHaveBeenCalledOnceWith(jasmine.objectContaining({ id: 'm1', teamId: 'A', timeZone: 'UTC', activeWipLimit: 5, location: 'Pune', email: 'anna.berg@example.com' }));
    expect(page.memberToEdit()).toBeNull();
  });

  it('counts roles, work and squads', () => {
    squad.inSquad('A', 'Alpha').load({ members: [ANNA, BOB, { id: 'm3', name: 'Lead', role: 'Cdl', teamId: 'A' }, EVE], workItems: [{ id: 'w1', assigneeId: 'm1' }] });
    const component = roster();

    expect([component.developerCount(), component.qaCount(), component.leadershipCount(), component.getAssignedCount('m1')]).toEqual([1, 1, 1, 1]);
    expect(ids(component.unassignedOrOtherMembers())).toEqual(['m9']);
    expect([component.getSquadName(null), component.getSquadName('a '), component.getSquadName('gone')]).toEqual(['No squad', 'Alpha', 'Alpha']);
    expect([{}, ANNA, EVE].map(member => component.getMemberSquadId(member as never))).toEqual(['', 'A', '']);
    expect([component.isMemberInSquad(ANNA as never, 'a'), component.isMemberInSquad({} as never, 'A')]).toEqual([true, false]);
    expect(new Set(['ScrumMaster', 'Developer', 'QaEngineer', 'Cdl', 'ProductOwner', 'ClientStakeholder', 'AgileCoach', 'x'].map(role => component.getRoleBadgeColor(role))).size).toBe(7);
    squad.state.currentTeam.set(null);
    expect(component.unassignedOrOtherMembers()).toEqual([]);
    expect(component.getSquadName('gone')).toBe('No squad');
  });

  it('moves members only for a Scrum Master', () => {
    spyOn(console, 'error');
    squad.load({ members: [ANNA, EVE] });
    const component = roster();
    const url = (id: string) => `/api/teammembers/${id}/squad`;
    const actions = [() => component.onLinkMember('m9'), () => component.onLinkAllUnassigned(), () => component.onAssignSquadId('m9', ' A ')];
    const noRequest = () => squad.http.expectNone(request => request.url.includes('/squad'));

    actions.forEach(action => action());
    noRequest();
    squad.asScrumMaster();
    component.onLinkMember('m9');
    component.onLinkMember('');
    component.onLinkAllUnassigned();
    noRequest();

    squad.inSquad('A');
    for (const action of actions) {
      action();
      const request = squad.http.expectOne(url('m9'));
      expect(request.request.body).toEqual({ teamId: 'A' });
      request.flush('no', { status: 500, statusText: 'Server Error' });
    }
    component.onAssignSquadId('m9', ' ');
    expect(squad.http.match(url('m9')).map(request => request.request.body.teamId)).toEqual([null]);
    squad.load({ members: [ANNA] });
    component.onLinkAllUnassigned();
    noRequest();
  });

  it('changes the join code and issues personal codes', () => {
    spyOn(console, 'error');
    const component = roster();
    component.onConfirmChangeJoinCode();
    squad.http.expectNone(request => request.url.includes('join-code'));
    squad.inSquad('A');

    component.onConfirmChangeJoinCode();
    squad.http.expectOne('/api/teams/A/join-code').flush({ id: 'A' });
    expect(squad.success).toHaveBeenCalledTimes(1);
    component.onConfirmChangeJoinCode();
    squad.http.expectOne('/api/teams/A/join-code').flush('no', { status: 500, statusText: 'x' });
    component.onIssueSignInCode(ANNA as never);
    squad.http.expectOne('/api/teammembers/m1/sign-in-code').flush({ code: 'ABCD' });
    expect(component.issuedCode()).toEqual({ memberId: 'm1', code: 'ABCD' });
    component.onIssueSignInCode(ANNA as never);
    squad.http.expectOne('/api/teammembers/m1/sign-in-code').flush('no', { status: 500, statusText: 'x' });
    expect(squad.error).toHaveBeenCalledTimes(2);
  });

  it('asks before removing a member', () => {
    const component = roster();
    const remove = spyOn(squad.state, 'deleteTeamMember');
    component.onConfirmDeleteMember();
    component.onDeleteMember(ANNA as never);
    component.onCancelDeleteMember();
    expect(component.memberToDelete()).toBeNull();
    component.onDeleteMember(ANNA as never);
    component.onConfirmDeleteMember();
    expect(remove).toHaveBeenCalledOnceWith('m1');
  });
});
