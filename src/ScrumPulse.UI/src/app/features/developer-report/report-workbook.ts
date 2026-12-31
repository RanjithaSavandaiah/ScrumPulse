import { DeveloperReport, ItemStates, SquadFigures } from '../../core/models/scrum.models';
import { Audience, fileNameOf, finishedPerHundredHours } from './report-document';

const states = (prefix: string, { total, done, testing, inProgress, notStarted, removed }: ItemStates) => ({
  [`${prefix} total`]: total,
  [`${prefix} done`]: done,
  [`${prefix} testing`]: testing,
  [`${prefix} in progress`]: inProgress,
  [`${prefix} not started`]: notStarted,
  [`${prefix} removed`]: removed
});

export function buildSheets(report: DeveloperReport, audience: Audience): Record<string, object[]> {
  return audience === 'management' ? squadSheets(report) : { ...developerSheets(report), ...squadSheets(report) };
}

function squadSheets({ squad }: DeveloperReport): Record<string, object[]> {
  const row = (label: string, value: (figures: SquadFigures) => number | null) => ({
    'Figure': label,
    'Whole period': value(squad.overall),
    'At the beginning': squad.earlier && value(squad.earlier),
    'At the end': squad.later && value(squad.later)
  });

  return {
    'Key figures': [
      row('Planned work delivered (%)', figures => figures.deliveredPercent),
      row('Story points delivered', figures => figures.deliveredPoints),
      row('User stories', figures => figures.storiesDelivered),
      row('Bugs fixed', figures => figures.bugsFixed),
      row('Bugs from production', figures => figures.bugsFromProduction),
      row('From request to done (days, median)', figures => figures.leadTimeDays),
      row('Time in work (h, median)', figures => figures.cycleTimeHours),
      row('Wait for a review (h, average)', figures => figures.reviewWaitHours),
      row('Blockers solved in time', figures => figures.blockersInTime),
      row('Blockers', figures => figures.blockersTotal)
    ],
    'Sprints': squad.sprints.map(sprint => ({
      'Sprint': sprint.name,
      'Goal': sprint.goal,
      'Planned points': sprint.committedPoints,
      'Delivered points': sprint.deliveredPoints,
      'User stories': sprint.storiesDelivered,
      'Bugs fixed': sprint.bugsFixed
    })),
    'Delivered': squad.delivered.map(item => ({
      'Key': item.key,
      'Title': item.title,
      'Type': item.type,
      'Sprint': item.sprint,
      'Done on': item.completedAtUtc?.slice(0, 10)
    }))
  };
}

function developerSheets(report: DeveloperReport): Record<string, object[]> {
  const items = report.developers.flatMap(developer => developer.items.map(item => ({ developer: developer.name, ...item })));

  return {
    'Order': report.developers.map(developer => ({
      'Position': developer.position,
      'Developer': developer.name,
      'Work items finished': developer.finished.value,
      'Position in items': developer.finished.position,
      'Estimated hours finished': developer.estimatedHours.value,
      'Position in hours': developer.estimatedHours.position,
      'Pull requests raised': developer.pullRequestsRaised.value,
      'Position in raised': developer.pullRequestsRaised.position,
      'Pull requests merged': developer.pullRequestsMerged.value,
      'Position in merged': developer.pullRequestsMerged.position
    })),
    'Context': report.developers.map(({ name, context, ...figures }) => ({
      'Developer': name,
      'Sprints worked in': context.sprintsActive,
      'Sprints in the report': report.sprints.length,
      'Capacity after leave (h)': context.capacityHours,
      'Days off': context.leaveDays,
      'Items per 100 h': finishedPerHundredHours({ name, context, ...figures }),
      'Stories and bugs finished': context.storiesAndBugsFinished,
      'Got a bug report afterwards': context.neededBugfix,
      'Pull requests open': context.pullRequestsOpen,
      'Pull requests abandoned': context.pullRequestsAbandoned,
      'Reviews given': context.reviewsGiven,
      'Wait for a review (h)': context.reviewWaitHours,
      'Median time per item (h)': context.cycleTimeHours,
      'Kudos': context.kudosReceived
    })),
    'Stories and bugs': report.developers.map(developer => ({
      'Developer': developer.name,
      ...states('Stories', developer.stories),
      ...states('Bugs', developer.bugs)
    })),
    'Per sprint': report.developers.map(developer => ({
      'Developer': developer.name,
      ...Object.fromEntries(report.sprints.map((sprint, index) => [sprint.name, developer.finishedPerSprint[index]]))
    })),
    'Counted items': items.filter(item => !item.carriedInto).map(item => ({
      'Developer': item.developer,
      'Key': item.key,
      'Title': item.title,
      'Type': item.type,
      'Part of': item.parentKey,
      'Sprint': item.sprint,
      'Done on': item.completedAtUtc?.slice(0, 10),
      'Estimated hours': item.estimatedHours
    })),
    'Copies left out': items.filter(item => item.carriedInto).map(item => ({
      'Developer': item.developer,
      'Key': item.key,
      'Title': item.title,
      'Sprint': item.sprint,
      'Continued as': item.carriedInto
    }))
  };
}

export async function saveWorkbook(report: DeveloperReport, audience: Audience): Promise<void> {
  // Loaded on demand, the library is large.
  const XLSX = await import('xlsx');
  const workbook = XLSX.utils.book_new();

  for (const [name, rows] of Object.entries(buildSheets(report, audience))) {
    XLSX.utils.book_append_sheet(workbook, XLSX.utils.json_to_sheet(rows), name);
  }

  XLSX.writeFile(workbook, fileNameOf(report, audience, 'xlsx'));
}
