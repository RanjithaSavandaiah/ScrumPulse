import { IconName } from '../../core/components/icon/icon.component';
import { Blocker, PullRequestLog, RetroActionItem, Sprint, TechDebtItem, WorkItem, WorkItemStatus, WorkItemType } from '../../core/models/scrum.models';
import { getInitials } from '../../core/utils/format-utils';

export type StageName = 'Planned' | 'Building' | 'Review' | 'Testing' | 'Done';

export const STATES: Record<WorkItemStatus, { label: string; stage: StageName }> = {
  Backlog: { label: 'Not started', stage: 'Planned' },
  InProgress: { label: 'In progress', stage: 'Building' },
  PrCreated: { label: 'Waits for a review', stage: 'Review' },
  PrApproved: { label: 'Approved', stage: 'Review' },
  Merged: { label: 'Merged', stage: 'Testing' },
  InQa: { label: 'Testing', stage: 'Testing' },
  Done: { label: 'Done', stage: 'Done' }
};

export const TYPES: Record<WorkItemType, { label: string; icon: IconName }> = {
  UserStory: { label: 'Story', icon: 'book-open' },
  Bug: { label: 'Bug', icon: 'shield-alert' },
  TaskPbi: { label: 'Task', icon: 'wrench' },
  TechDebtSpike: { label: 'Tech debt', icon: 'lightbulb' }
};

const STAGES: StageName[] = ['Planned', 'Building', 'Review', 'Testing', 'Done'];
const STAGES_WITH_WAITING: StageName[] = ['Building', 'Review', 'Testing'];

const WAITING_AFTER_DAYS = 2;
const STUCK_AFTER_DAYS = 4;
const REVIEW_AFTER_DAYS = 1;

export type Pace = 'flowing' | 'slow' | 'stuck';

export interface StageItem {
  item: WorkItem;
  initials: string;
  pace: Pace;
  isBlocked: boolean;
  /** What is going on, in words. */
  news: string;
}

export interface Stage {
  name: StageName;
  count: number;
  averageDays: number;
  pace: Pace;
  items: StageItem[];
}

/** What is being worked on, and what is planned or done in this sprint. */
export function workInSprint(items: WorkItem[], sprint: Sprint | null): WorkItem[] {
  return items.filter(item =>
    sprint
      ? item.sprintId === sprint.id || (item.status !== 'Done' && item.status !== 'Backlog')
      : item.status !== 'Done');
}

/** Blocked work comes first, then what waits longest. */
export function stagesOf(items: WorkItem[], blockers: Blocker[]): Stage[] {
  const blockerOf = new Map(blockers.filter(blocker => !blocker.isResolved).map(blocker => [blocker.workItemId, blocker]));

  return STAGES.map(name => {
    const here = items
      .filter(item => STATES[item.status].stage === name)
      .sort((left, right) => Number(blockerOf.has(right.id)) - Number(blockerOf.has(left.id)) || daysWaiting(right) - daysWaiting(left));
    const averageDays = here.length === 0 ? 0 : here.reduce((sum, item) => sum + daysWaiting(item), 0) / here.length;

    return {
      name,
      count: here.length,
      averageDays,
      pace: paceOf(name, averageDays),
      items: here.map(item => ({
        item,
        initials: item.assigneeName ? getInitials(item.assigneeName) : '?',
        pace: paceOf(name, daysWaiting(item)),
        isBlocked: blockerOf.has(item.id),
        news: newsOf(item, blockerOf.get(item.id))
      }))
    };
  });
}

function newsOf(item: WorkItem, blocker: Blocker | undefined): string {
  if (blocker) return `Blocked: ${blocker.title}`;
  if (paceOf(STATES[item.status].stage, daysWaiting(item)) === 'flowing') return STATES[item.status].label;
  return `${STATES[item.status].label} for ${duration(daysWaiting(item))}`;
}

/** The stage in which work waits longest altogether, or null when nothing piles up. */
export function bottleneckOf(stages: Stage[]): Stage | null {
  const waiting = stages
    .filter(({ name, count, averageDays }) => STAGES_WITH_WAITING.includes(name) && count > 1 && averageDays >= 1)
    .sort((left, right) => right.count * right.averageDays - left.count * left.averageDays);
  return waiting[0] ?? null;
}

const daysWaiting = (item: WorkItem) => item.daysInCurrentStatus ?? 0;

/** Waiting is normal before work starts, and over when it is done. */
function paceOf(stage: StageName, days: number): Pace {
  if (!STAGES_WITH_WAITING.includes(stage) || days < WAITING_AFTER_DAYS) return 'flowing';
  return days < STUCK_AFTER_DAYS ? 'slow' : 'stuck';
}

export interface Attention {
  id: string;
  text: string;
  detail: string;
  isUrgent: boolean;
}

/** What waits longest for somebody to do something. */
export function needsAttention(items: WorkItem[], blockers: Blocker[]): Attention[] {
  const shown = new Set(items.map(item => item.id));
  const blocking = blockers
    .filter(blocker => !blocker.isResolved && (!blocker.workItemId || shown.has(blocker.workItemId)))
    .map(blocker => ({
      id: blocker.id,
      text: blocker.title,
      detail: `Blocked for ${duration(blocker.hoursWaiting / 24)}`,
      isUrgent: blocker.isSlaBreached,
      days: blocker.hoursWaiting / 24
    }));

  const stuck = items
    .filter(item => STAGES_WITH_WAITING.includes(STATES[item.status].stage) && daysWaiting(item) >= (item.status === 'PrCreated' ? REVIEW_AFTER_DAYS : STUCK_AFTER_DAYS))
    .map(item => ({
      id: item.id,
      text: item.title === item.key ? item.key : `${item.key} ${item.title}`,
      detail: `${STATES[item.status].label} for ${duration(daysWaiting(item))}`,
      isUrgent: false,
      days: daysWaiting(item)
    }));

  return [...blocking, ...stuck].sort((left, right) => Number(right.isUrgent) - Number(left.isUrgent) || right.days - left.days);
}

export function duration(days: number): string {
  const [amount, unit] = days < 1 ? [Math.max(1, Math.round(days * 24)), 'hour'] : [Math.round(days), 'day'];
  return `${amount} ${unit}${amount === 1 ? '' : 's'}`;
}

/** The repository in the link of a pull request on GitHub, Azure DevOps or GitLab. */
export function repositoryOf(prUrl: string): string | null {
  const match = /\/_git\/([^/]+)|\/([^/]+\/[^/]+)\/(?:pull|-\/merge_requests)\//.exec(prUrl);
  return match?.[1] ?? match?.[2] ?? null;
}

export interface KeyFigure {
  label: string;
  value: number;
  detail: string;
  icon: IconName;
  tab: string;
}

export interface SquadWork {
  items: WorkItem[];
  blockers: Blocker[];
  pullRequests: PullRequestLog[];
  sprint: Sprint | null;
  retroActions: RetroActionItem[];
  techDebt: TechDebtItem[];
}

export function keyFigures({ items, blockers, pullRequests, sprint, retroActions, techDebt }: SquadWork): KeyFigure[] {
  const inStage = (stage: StageName) => items.filter(item => STATES[item.status].stage === stage).length;
  const open = blockers.filter(blocker => !blocker.isResolved);
  const late = open.filter(blocker => blocker.isSlaBreached).length;

  const recent = pullRequests.filter(pullRequest => !sprint || pullRequest.sprintId === sprint.id);
  const merged = recent.filter(pullRequest => pullRequest.reviewStatus === 'Merged').length;
  const repositories = new Set(recent.map(pullRequest => repositoryOf(pullRequest.prUrl)).filter(name => name)).size;

  const openActions = retroActions.filter(action => !action.isCompleted).length;
  const openDebt = techDebt.filter(debt => debt.status !== 'Resolved').length;

  return [
    {
      label: 'Being worked on',
      value: inStage('Building') + inStage('Review') + inStage('Testing'),
      detail: `${inStage('Building')} in development, ${inStage('Review')} in review, ${inStage('Testing')} in testing`,
      icon: 'activity',
      tab: 'lifecycle'
    },
    {
      label: 'Pull requests',
      value: recent.length,
      // Without links the repositories are not known.
      detail: `${merged} merged${repositories === 0 ? '' : `, in ${repositories} ${repositories === 1 ? 'repository' : 'repositories'}`}`,
      icon: 'git-pull-request',
      tab: 'pr-metrics'
    },
    {
      label: 'Blockers',
      value: open.length,
      detail: late === 0 ? 'None of them is late' : `${late} open longer than agreed`,
      icon: 'shield-alert',
      tab: 'blockers'
    },
    {
      label: 'Improvements',
      value: openActions + openDebt,
      detail: `${openActions} open from retrospectives, ${openDebt} tech debt`,
      icon: 'lightbulb',
      tab: 'retro'
    }
  ];
}
