import { Blocker, Sprint, WorkItem, WorkItemStatus } from '../../core/models/scrum.models';
import { SquadWork, bottleneckOf, duration, keyFigures, needsAttention, repositoryOf, stagesOf, workInSprint } from './squad-work';

const item = (id: string, change: Partial<WorkItem> = {}) =>
  ({ id, key: id, title: 'Login', type: 'UserStory', status: 'InProgress', priority: 'Medium', storyPoints: 3, assigneeName: 'Anna Berg', ...change }) as WorkItem;
const blocker = (id: string, change: Partial<Blocker> = {}) =>
  ({ id, title: id, isResolved: false, isSlaBreached: false, hoursWaiting: 5, ...change }) as Blocker;
const sprint = { id: 's1' } as Sprint;
const many = (count: number, change: Partial<WorkItem>) => Array.from({ length: count }, (_, index) => item(`${change.status}${index}`, change));

describe('Work on the overview', () => {
  it('belongs to the sprint, or is still being worked on', () => {
    const items = [
      item('done', { status: 'Done', sprintId: 's1' }), item('done earlier', { status: 'Done', sprintId: 's0' }), item('left over', { sprintId: 's0' }),
      item('later', { status: 'Backlog', sprintId: 's2' }), item('planned', { status: 'Backlog', sprintId: 's1' })
    ];

    expect(workInSprint(items, sprint).map(({ id }) => id)).toEqual(['done', 'left over', 'planned']);
    expect(workInSprint(items, null).map(({ id }) => id)).toEqual(['left over', 'later', 'planned']);
  });

  it('puts each item in the stage of its state', () => {
    const states: WorkItemStatus[] = ['Backlog', 'InProgress', 'PrCreated', 'PrApproved', 'Merged', 'InQa', 'Done'];

    expect(stagesOf(states.map(status => item(status, { status })), []).map(({ name, items }) => [name, items.map(entry => entry.item.id)])).toEqual([
      ['Planned', ['Backlog']], ['Building', ['InProgress']], ['Review', ['PrCreated', 'PrApproved']], ['Testing', ['Merged', 'InQa']], ['Done', ['Done']]
    ]);
  });

  it('starts with what is blocked, then what waits longest, and says why', () => {
    const items = [item('new'), item('old', { daysInCurrentStatus: 9 }), item('blocked', { assigneeName: undefined, daysInCurrentStatus: 1 })];
    const { items: building, averageDays } = stagesOf(items, [blocker('VPN', { workItemId: 'blocked' }), blocker('b2', { workItemId: 'new', isResolved: true })])[1];

    expect(building.map(({ item: { id }, isBlocked, initials, news }) => [id, isBlocked, initials, news])).toEqual([
      ['blocked', true, '?', 'Blocked: VPN'], ['old', false, 'AB', 'In progress for 9 days'], ['new', false, 'AB', 'In progress']
    ]);
    expect(averageDays).toBeCloseTo(10 / 3);
  });

  it('is slow after two days and stuck after four, except where waiting is normal', () => {
    const paces = (status: WorkItemStatus) => stagesOf([5, 3, 1].map(days => item(`${days}`, { status, daysInCurrentStatus: days })), [])
      .filter(({ count }) => count > 0)
      .flatMap(({ pace, items }) => [pace, ...items.map(entry => entry.pace)]);

    expect(paces('InQa')).toEqual(['slow', 'stuck', 'slow', 'flowing']);
    expect(paces('Backlog')).toEqual(['flowing', 'flowing', 'flowing', 'flowing']);
    expect(paces('Done')).toEqual(['flowing', 'flowing', 'flowing', 'flowing']);
  });

  it('names the stage where work waits longest altogether', () => {
    const waiting = (review: number, testing: number) => bottleneckOf(stagesOf([
      ...many(review, { status: 'PrCreated', daysInCurrentStatus: 3 }), ...many(testing, { status: 'InQa', daysInCurrentStatus: 2 }), ...many(9, { status: 'Backlog', daysInCurrentStatus: 40 })
    ], []))?.name;

    expect([waiting(3, 3), waiting(2, 6), waiting(1, 1)]).toEqual(['Review', 'Testing', undefined]);
    expect(bottleneckOf(stagesOf(many(8, { status: 'InProgress', daysInCurrentStatus: 0.5 }), []))).toBeNull();
  });

  it('lists what waits longest, late blockers first', () => {
    const items = [
      item('stuck', { daysInCurrentStatus: 6 }), item('fine', { daysInCurrentStatus: 2 }), item('review', { status: 'PrCreated', title: 'review', daysInCurrentStatus: 1.2 }),
      item('planned', { status: 'Backlog', daysInCurrentStatus: 30 }), item('new')
    ];
    const blockers = [
      blocker('late', { isSlaBreached: true, hoursWaiting: 30 }), blocker('fresh', { workItemId: 'fine' }), blocker('solved', { isResolved: true }), blocker('of another', { workItemId: 'elsewhere' })
    ];

    expect(needsAttention(items, blockers).map(({ text, detail }) => `${text}: ${detail}`)).toEqual([
      'late: Blocked for 1 day', 'stuck Login: In progress for 6 days', 'review: Waits for a review for 1 day', 'fresh: Blocked for 5 hours'
    ]);
    expect([0, 1 / 24, 0.5, 2.4].map(duration)).toEqual(['1 hour', '1 hour', '12 hours', '2 days']);
  });

  it('finds the repository in the link of a pull request', () => {
    expect([
      'https://dev.azure.com/org/project/_git/payroll/pullrequest/7',
      'https://github.com/org/app/pull/7',
      'https://gitlab.com/org/app/-/merge_requests/7',
      ''
    ].map(repositoryOf)).toEqual(['payroll', 'org/app', 'org/app', null]);
  });

  it('counts the key figures of the sprint', () => {
    const work = {
      items: [item('a'), item('b', { status: 'InQa' }), item('c', { status: 'PrCreated' }), item('d', { status: 'Done' })],
      blockers: [blocker('b1'), blocker('b2', { isResolved: true })],
      pullRequests: [
        { sprintId: 's1', reviewStatus: 'Merged', prUrl: 'https://github.com/org/app/pull/7' }, { sprintId: 's1', reviewStatus: 'InReview', prUrl: '' }, { sprintId: 's0', reviewStatus: 'Merged', prUrl: '' }
      ],
      retroActions: [{ isCompleted: false }, { isCompleted: true }],
      techDebt: [{ status: 'Identified' }, { status: 'Resolved' }],
      sprint
    } as unknown as SquadWork;
    const texts = (data: SquadWork) => keyFigures(data).map(({ value, detail }) => `${value}: ${detail}`);

    expect(texts(work)).toEqual([
      '3: 1 in development, 1 in review, 1 in testing', '2: 1 merged, in 1 repository', '1: None of them is late', '2: 1 open from retrospectives, 1 tech debt'
    ]);
    expect(texts({ ...work, sprint: null, blockers: [blocker('b1', { isSlaBreached: true })] }).slice(1, 3)).toEqual(['3: 2 merged, in 1 repository', '1: 1 open longer than agreed']);
    expect(texts({ ...work, pullRequests: [] })[1]).toBe('0: 0 merged');
  });
});
