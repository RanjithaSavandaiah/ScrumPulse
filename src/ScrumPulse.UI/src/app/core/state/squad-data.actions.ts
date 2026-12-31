import { Action } from '@ngrx/store';
import {
  BlockerActions,
  KudosActions,
  LeaveActions,
  PullRequestActions,
  RetroActions,
  ReviewActions,
  SprintActions,
  StandupActions,
  TeamMemberActions,
  TechHubActions,
  WorkItemActions
} from '.';

/** Without the 1:1 reviews, only a Scrum Master may load those. */
export const LOAD_SQUAD_DATA: readonly Action[] = [
  SprintActions.loadSprints(),
  TeamMemberActions.loadTeamMembers(),
  WorkItemActions.loadWorkItems(),
  BlockerActions.loadBlockers(),
  StandupActions.loadStandups(),
  LeaveActions.loadLeaves(),
  LeaveActions.loadHolidays(),
  RetroActions.loadRetros(),
  KudosActions.loadKudos(),
  TechHubActions.loadTechHub(),
  PullRequestActions.loadPullRequests(),
  PullRequestActions.loadDeveloperPrMetrics()
];

export const EMPTY_SQUAD_DATA: readonly Action[] = [
  SprintActions.loadSprintsSuccess({ sprints: [] }),
  TeamMemberActions.loadTeamMembersSuccess({ members: [] }),
  WorkItemActions.loadWorkItemsSuccess({ items: [] }),
  BlockerActions.loadBlockersSuccess({ blockers: [] }),
  StandupActions.loadStandupsSuccess({ standups: [] }),
  LeaveActions.loadLeavesSuccess({ leaves: [] }),
  LeaveActions.loadHolidaysSuccess({ holidays: [] }),
  ReviewActions.loadFeedbacksSuccess({ feedbacks: [] }),
  RetroActions.loadRetrosSuccess({ cards: [], actions: [] }),
  KudosActions.loadKudosSuccess({ kudos: [] }),
  TechHubActions.loadTechHubSuccess({ techDebt: [], techTalks: [] }),
  PullRequestActions.loadPullRequestsSuccess({ prLogs: [] }),
  PullRequestActions.loadDeveloperPrMetricsSuccess({ metrics: [] })
];
