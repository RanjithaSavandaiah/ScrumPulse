import { DeveloperFigures, DeveloperReport, SquadFigures, SquadResults } from '../../core/models/scrum.models';

const position = (value: number, place: number | null) => ({ value, position: place });
const states = (total: number) => ({ total, done: total, testing: 0, inProgress: 0, notStarted: 0, removed: 0 });

export function figures(name: string, finished: number, change: Partial<DeveloperFigures> = {}, context: Partial<DeveloperFigures['context']> = {}): DeveloperFigures {
  return {
    memberId: name,
    name,
    position: 1,
    finished: position(finished, 1),
    estimatedHours: position(finished * 4, 1),
    pullRequestsRaised: position(4, 1),
    pullRequestsMerged: position(3, 1),
    context: {
      sprintsActive: 2, capacityHours: 80, leaveDays: 0, storiesAndBugsFinished: 5, neededBugfix: 1, pullRequestsOpen: 1, pullRequestsAbandoned: 0,
      reviewsGiven: 2, reviewWaitHours: 4.5, cycleTimeHours: null, kudosReceived: 0, ...context
    },
    stories: states(3),
    bugs: states(2),
    finishedPerSprint: [finished, 0],
    items: [],
    ...change
  };
}

export function squadFigures(change: Partial<SquadFigures> = {}): SquadFigures {
  return {
    deliveredPercent: 90, deliveredPoints: 27, storiesDelivered: 6, bugsFixed: 3, bugsFromProduction: 1, leadTimeDays: 8, cycleTimeHours: 20, reviewWaitHours: 5, blockersInTime: 2, blockersTotal: 3, ...change
  };
}

export function squad(change: Partial<SquadResults> = {}): SquadResults {
  return {
    overall: squadFigures(),
    earlier: null,
    later: null,
    sprints: [
      { name: 'Sprint 1', goal: 'Pay by invoice', committedPoints: 20, deliveredPoints: 10, storiesDelivered: 4, bugsFixed: 1 },
      { name: 'Sprint 2', goal: '', committedPoints: 0, deliveredPoints: 17, storiesDelivered: 2, bugsFixed: 2 }
    ],
    delivered: [
      { key: 'SP-7', title: 'Login', type: 'UserStory', sprint: 'Sprint 1', completedAtUtc: '2026-03-05T10:00:00Z' },
      { key: 'SP-8', title: 'SP-8', type: 'Bug', sprint: 'Sprint 1', completedAtUtc: null }
    ],
    ...change
  };
}

export function report(change: Partial<DeveloperReport> = {}): DeveloperReport {
  return {
    squadName: 'Payslips',
    sprints: ['Sprint 1', 'Sprint 2'].map((name, index) => ({ id: `s${index + 1}`, name, startDate: '2026-03-02', endDate: '2026-03-13' })),
    runningSprint: null,
    firstDay: '2026-03-02T00:00:00Z',
    lastDay: '2026-03-27T00:00:00Z',
    squad: squad(),
    developers: [figures('Anna', 6), figures('Bob', 3, { position: 2, finished: position(3, 2) })],
    carriedOver: 0,
    withoutEstimate: 0,
    lastSyncedAtUtc: null,
    generatedAtUtc: '2026-03-28T10:00:00Z',
    ...change
  };
}
