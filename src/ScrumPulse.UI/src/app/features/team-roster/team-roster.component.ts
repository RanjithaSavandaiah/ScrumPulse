import { Component, computed, inject, signal } from '@angular/core';

import { forkJoin } from 'rxjs';
import { ScrumStateService } from '../../core/services/scrum-state.service';
import { MemberSessionService } from '../../core/services/member-session.service';
import { DialogSaves } from '../../core/services/dialog-saves.service';
import { TeamMemberActions } from '../../core/state';
import { NotificationService } from '../../core/services/notification.service';
import { IconComponent } from '../../core/components/icon/icon.component';
import { ConfirmModalComponent } from '../../core/components/confirm-modal/confirm-modal.component';
import { ConfigureGatesModalComponent } from '../work-items/components/configure-gates-modal/configure-gates-modal.component';
import { TeamMember } from '../../core/models/scrum.models';
import { CORE_PIPES } from '../../core/pipes';
import { isLeadershipRole } from '../../core/utils/format-utils';
import { locationsOf } from '../../core/utils/holiday-calendar';
import { AddMemberModalComponent, NewMember } from './components/add-member-modal/add-member-modal.component';

export const DEFAULT_ACTIVE_WIP_LIMIT = 3;
export const MAX_AVATAR_INITIALS_LENGTH = 2;

@Component({
  selector: 'app-team-roster',
  imports: [IconComponent, AddMemberModalComponent, ConfirmModalComponent, ConfigureGatesModalComponent, ...CORE_PIPES],
  templateUrl: './team-roster.component.html',
  styleUrl: './team-roster.component.css'
})
export class TeamRosterComponent {
  state = inject(ScrumStateService);
  private readonly memberSession = inject(MemberSessionService);
  private readonly saves = inject(DialogSaves);
  notification = inject(NotificationService);

  readonly showAddModal = signal(false);
  readonly memberToEdit = signal<TeamMember | null>(null);
  readonly locations = computed(() => locationsOf(this.state.squadMembers()));
  readonly showConfigureGatesModal = signal(false);
  readonly showChangeJoinCode = signal(false);
  readonly memberToDelete = signal<TeamMember | null>(null);

  /** Only shown once, the server keeps a hash. */
  readonly issuedCode = signal<{ memberId: string; code: string } | null>(null);

  readonly developerCount = computed(() => this.state.squadMembers().filter(member => member.role === 'Developer').length);
  readonly qaCount = computed(() => this.state.squadMembers().filter(member => member.role === 'QaEngineer').length);
  readonly leadershipCount = computed(() => this.state.squadMembers().filter(member => isLeadershipRole(member.role)).length);

  readonly unassignedOrOtherMembers = computed(() => {
    const current = this.state.currentTeam();
    if (!current) return [];
    return this.state.members().filter(member => member.teamId !== current.id);
  });

  getAssignedCount(memberId: string): number {
    return this.state.workItems().filter(item => item.assigneeId === memberId && item.status !== 'Done').length;
  }

  getRoleBadgeColor(role: string): string {
    switch (role) {
      case 'ScrumMaster': return 'var(--warning-text)';
      case 'Developer': return 'var(--primary-text)';
      case 'QaEngineer': return 'var(--success-text)';
      case 'Cdl': return 'var(--purple-text)';
      case 'ProductOwner':
      case 'ClientStakeholder': return 'var(--secondary-text)';
      case 'AgileCoach': return 'var(--pink-text)';
      default: return 'var(--text-secondary)';
    }
  }

  getSquadName(teamId?: string | null): string {
    if (!teamId) return 'No squad';
    const cleanId = teamId.toLowerCase().trim();
    const squad = this.state.teams().find(team => team.id.toLowerCase().trim() === cleanId);
    return squad ? squad.name : (this.state.currentTeam()?.name || 'No squad');
  }

  getMemberSquadId(member: TeamMember): string {
    if (!member.teamId) return '';
    const cleanId = member.teamId.toLowerCase().trim();
    const squad = this.state.teams().find(team => team.id.toLowerCase().trim() === cleanId);
    return squad ? squad.id : '';
  }

  isMemberInSquad(member: TeamMember, squadId: string): boolean {
    if (!member.teamId || !squadId) return false;
    return member.teamId.toLowerCase().trim() === squadId.toLowerCase().trim();
  }

  onLinkMember(memberId: string): void {
    if (!this.state.canEditOrDelete() || !memberId) return;
    const current = this.state.currentTeam();
    if (!current) return;
    this.state.assignMemberSquad(memberId, current.id).subscribe({
      error: (failure: Error) => this.notification.showError('Squad Not Changed', failure.message)
    });
  }

  onLinkAllUnassigned(): void {
    if (!this.state.canEditOrDelete()) return;
    const current = this.state.currentTeam();
    if (!current) return;
    const toLink = this.unassignedOrOtherMembers();
    if (toLink.length === 0) return;

    forkJoin(toLink.map(member => this.state.assignMemberSquad(member.id, current.id))).subscribe({
      error: (failure: Error) => this.notification.showError('Squad Not Changed', failure.message)
    });
  }

  onAssignSquadId(memberId: string, targetTeamId: string | null): void {
    if (!this.state.canEditOrDelete()) return;
    const teamId = targetTeamId && targetTeamId.trim() ? targetTeamId.trim() : null;
    this.state.assignMemberSquad(memberId, teamId).subscribe({
      error: (failure: Error) => this.notification.showError('Squad Not Changed', failure.message)
    });
  }

  onSaveMember(entry: NewMember): void {
    const parts = entry.name.split(/\s+/);
    const details = {
      ...entry,
      // The server needs an address.
      email: entry.email || `${parts.join('.').toLowerCase()}@scrumpulse.io`,
      avatar: parts.map(part => part[0]).join('').toUpperCase().slice(0, MAX_AVATAR_INITIALS_LENGTH)
    };

    const person = this.memberToEdit();
    if (person) {
      this.saves.closeWhenSaved(TeamMemberActions.updateTeamMemberSuccess, () => this.state.updateTeamMember({ ...person, ...details }), () => this.memberToEdit.set(null));
      return;
    }

    const member = {
      ...details,
      timeZone: 'Asia/Kolkata (IST)',
      activeWipLimit: DEFAULT_ACTIVE_WIP_LIMIT,
      teamId: this.state.currentTeam()?.id
    };

    this.saves.closeWhenSaved(TeamMemberActions.createTeamMemberSuccess, () => this.state.createTeamMember(member), () => this.showAddModal.set(false));
  }

  onConfirmChangeJoinCode(): void {
    const team = this.state.currentTeam();
    this.showChangeJoinCode.set(false);
    if (!team) return;

    this.state.changeJoinCode(team.id).subscribe({
      next: () => this.notification.showSuccess('Join Code Changed', 'The old code no longer works.', 'shield-check'),
      error: error => {
        console.error('[TeamRosterComponent] Failed to change the join code:', error);
        this.notification.showError('Join Code Not Changed', 'The old code still works. Please try again.');
      }
    });
  }

  onIssueSignInCode(member: TeamMember): void {
    this.memberSession.issueSignInCode(member.id).subscribe({
      next: ({ code }) => this.issuedCode.set({ memberId: member.id, code }),
      error: error => {
        console.error('[TeamRosterComponent] Failed to create a sign-in code:', error);
        this.notification.showError('Code Not Created', 'The sign-in code could not be created. Please try again.');
      }
    });
  }

  onDeleteMember(member: TeamMember): void {
    this.memberToDelete.set(member);
  }

  onConfirmDeleteMember(): void {
    const member = this.memberToDelete();
    if (member) {
      this.state.deleteTeamMember(member.id);
      this.memberToDelete.set(null);
    }
  }

  onCancelDeleteMember(): void {
    this.memberToDelete.set(null);
  }
}
