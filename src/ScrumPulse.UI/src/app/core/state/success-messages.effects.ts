import { inject, Service } from '@angular/core';
import { Actions, createEffect, ofType } from '@ngrx/effects';
import { ActionCreator, Creator, Store } from '@ngrx/store';
import { merge } from 'rxjs';
import { tap } from 'rxjs/operators';
import { IconName } from '../components/icon/icon.component';
import { NotificationService } from '../services/notification.service';
import { BlockerActions } from './blockers/blockers.actions';
import { KudosActions } from './kudos/kudos.actions';
import { LeaveActions } from './leaves/leaves.actions';
import { PullRequestActions } from './pull-requests/pull-requests.actions';
import { RetroActions } from './retros/retros.actions';
import { ReviewActions } from './reviews/reviews.actions';
import { SprintActions } from './sprints/sprints.actions';
import { StandupActions } from './standups/standups.actions';
import { TeamMemberActions } from './team-members/team-members.actions';
import { selectAllMembers } from './team-members/team-members.selectors';
import { TechHubActions } from './tech-hub/tech-hub.actions';
import { WorkItemActions } from './work-items/work-items.actions';

/** Shows a message after the server has saved something. */
@Service({ autoProvided: false })
export class SuccessMessagesEffects {
  private readonly actions$ = inject(Actions);
  private readonly notification = inject(NotificationService);
  private readonly members = inject(Store).selectSignal(selectAllMembers);

  readonly showSuccess$ = createEffect(
    () =>
      merge(
        this.confirm(BlockerActions.createBlockerSuccess, ({ blocker }) => ['Blocker Logged', `Blocker "${blocker.title}" was added.`, 'shield-alert']),
        this.confirm(BlockerActions.updateBlockerSuccess, ({ blocker }) => ['Blocker Updated', `Blocker "${blocker.title}" was updated.`, 'shield-alert']),
        this.confirm(BlockerActions.resolveBlockerSuccess, ({ blocker }) => ['Blocker Resolved', `Blocker "${blocker.title}" was resolved.`, 'check-circle']),
        this.confirm(BlockerActions.deleteBlockerSuccess, () => ['Blocker Deleted', 'The blocker was removed.', 'trash-2']),

        this.confirm(LeaveActions.submitLeaveSuccess, ({ leave }) => ['Leave Booked', `${leave.leaveType} for ${this.nameOf(leave.teamMemberId)} was added.`, 'palmtree']),
        this.confirm(LeaveActions.updateLeaveSuccess, ({ leave }) => ['Leave Updated', `${leave.leaveType} for ${this.nameOf(leave.teamMemberId)} was updated.`, 'palmtree']),
        this.confirm(LeaveActions.deleteLeaveSuccess, () => ['Leave Cancelled', 'Leave booking removed.', 'trash-2']),
        this.confirm(LeaveActions.addHolidaysSuccess, ({ holidays }) => ['Public Holidays Saved', `${holidays.length} ${holidays.length === 1 ? 'day was' : 'days were'} saved.`, 'calendar']),
        this.confirm(LeaveActions.deleteHolidaySuccess, () => ['Public Holiday Removed', 'It is a normal working day again.', 'trash-2']),

        this.confirm(KudosActions.giveKudosSuccess, ({ kudos }) => ['Kudos Awarded', `Kudos for ${this.nameOf(kudos.receiverId)} was added.`, 'gift']),

        this.confirm(ReviewActions.submitFeedbackSuccess, ({ feedback }) => ['Review Saved', `Monthly 1:1 review for ${this.nameOf(feedback.teamMemberId)} was added.`, 'file-text']),
        this.confirm(ReviewActions.updateFeedbackSuccess, ({ feedback }) => ['Review Updated', `Monthly 1:1 review for ${this.nameOf(feedback.teamMemberId)} was updated.`, 'file-text']),
        this.confirm(ReviewActions.deleteFeedbackSuccess, () => ['Review Deleted', 'Monthly feedback record removed.', 'trash-2']),

        this.confirm(RetroActions.createRetroCardSuccess, () => ['Retro Card Added', 'Retrospective note was added.', 'rotate-cw']),
        this.confirm(RetroActions.updateRetroCardSuccess, () => ['Retro Card Updated', 'Retrospective note was updated.', 'rotate-cw']),
        this.confirm(RetroActions.deleteRetroCardSuccess, () => ['Retro Card Deleted', 'Retrospective item removed from board.', 'trash-2']),
        this.confirm(RetroActions.createRetroActionSuccess, ({ action }) => ['Action Item Added', `Action item "${action.title}" was added.`, 'check-circle']),
        this.confirm(RetroActions.updateRetroActionSuccess, ({ action }) => ['Action Item Updated', `Action item "${action.title}" was updated.`, 'check-circle']),
        this.confirm(RetroActions.deleteRetroActionSuccess, () => ['Action Item Deleted', 'Retro action item removed.', 'trash-2']),

        this.confirm(SprintActions.createSprintSuccess, ({ sprint }) => ['Sprint Created', `Sprint "${sprint.name}" was added.`, 'calendar']),
        this.confirm(SprintActions.updateSprintSuccess, ({ sprint }) => ['Sprint Updated', `Sprint "${sprint.name}" was updated.`, 'calendar']),
        this.confirm(SprintActions.deleteSprintSuccess, () => ['Sprint Deleted', 'The sprint was deleted.', 'trash-2']),

        this.confirm(StandupActions.submitStandupSuccess, ({ standup }) => ['Standup Logged', `Daily standup for ${this.nameOf(standup.teamMemberId)} was added.`, 'zap']),
        this.confirm(StandupActions.updateStandupSuccess, ({ standup }) => ['Standup Updated', `Daily standup for ${this.nameOf(standup.teamMemberId)} was updated.`, 'zap']),
        this.confirm(StandupActions.deleteStandupSuccess, () => ['Standup Deleted', 'The standup update has been removed.', 'trash-2']),

        this.confirm(TeamMemberActions.createTeamMemberSuccess, ({ member }) => ['Team Member Added', `"${member.name}" was added.`, 'users']),
        this.confirm(TeamMemberActions.updateTeamMemberSuccess, ({ member }) => ['Team Member Updated', `"${member.name}" was updated.`, 'users']),
        this.confirm(TeamMemberActions.deleteTeamMemberSuccess, () => ['Team Member Removed', 'Removed from the team roster.', 'trash-2']),

        this.confirm(TechHubActions.createTechDebtSuccess, ({ item }) => ['Tech Debt Logged', `Tech debt "${item.title}" was added.`, 'wrench']),
        this.confirm(TechHubActions.updateTechDebtSuccess, ({ item }) => ['Tech Debt Updated', `Tech debt "${item.title}" was updated.`, 'wrench']),
        this.confirm(TechHubActions.resolveTechDebtSuccess, ({ item }) => ['Tech Status Updated', `Marked as ${item.status}.`, 'check-circle']),
        this.confirm(TechHubActions.deleteTechDebtSuccess, () => ['Tech Debt Deleted', 'Item removed from tech hub.', 'trash-2']),
        this.confirm(TechHubActions.logTechTalkSuccess, ({ log }) => ['Tech Talk Scheduled', `Tech talk "${log.topic}" was added.`, 'book-open']),
        this.confirm(TechHubActions.updateTechTalkSuccess, ({ log }) => ['Tech Talk Updated', `Tech talk "${log.topic}" was updated.`, 'book-open']),
        this.confirm(TechHubActions.deleteTechTalkSuccess, () => ['Tech Talk Deleted', 'The tech talk was removed.', 'trash-2']),

        this.confirm(WorkItemActions.createWorkItemSuccess, ({ item }) => ['Work Item Added', `"${item.title}" was added.`, 'check-circle']),
        this.confirm(WorkItemActions.updateWorkItemSuccess, ({ item }) => ['Work Item Updated', `"${item.title}" was updated.`, 'check-circle']),
        this.confirm(WorkItemActions.deleteWorkItemSuccess, () => ['Work Item Deleted', 'The work item was removed.', 'trash-2']),
        this.confirm(WorkItemActions.updateQualityGatesSuccess, ({ item }) => ['Quality Gates Saved', `DoR / DoD criteria updated for "${item.title}".`, 'shield-check']),

        this.confirm(PullRequestActions.createPullRequestLogSuccess, ({ log }) => ['Pull Request Logged', `${log.prNumber} was added.`, 'git-pull-request']),
        this.confirm(PullRequestActions.deletePullRequestLogSuccess, () => ['Pull Request Deleted', 'Pull request record removed.', 'trash-2'])
      ),
    { dispatch: false }
  );

  private confirm<C extends ActionCreator<string, Creator>>(creator: C, describe: (action: ReturnType<C>) => [title: string, message: string, icon: IconName]) {
    return this.actions$.pipe(
      ofType(creator),
      tap(action => this.notification.showSuccess(...describe(action as ReturnType<C>)))
    );
  }

  private nameOf(memberId: string | undefined): string {
    return this.members().find(member => member.id === memberId)?.name ?? 'team member';
  }
}
