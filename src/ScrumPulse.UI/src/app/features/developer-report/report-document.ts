import { DeveloperFigures, DeveloperReport, ItemStates, Measure, ReportItem, SquadFigures } from '../../core/models/scrum.models';

/**
 * The report as a document of its own. The screen, the saved file and the printed page all use it, so they always
 * show the same.
 */

/** Management and clients get the results of the squad. Figures about people stay with the Scrum Master. */
export type Audience = 'scrum-master' | 'management';

type MeasureName = 'finished' | 'estimatedHours' | 'pullRequestsRaised' | 'pullRequestsMerged';

interface MeasureText {
  name: MeasureName;
  title: string;
  explanation: string;
}

const MEASURES: MeasureText[] = [
  { name: 'finished', title: 'Work items finished', explanation: 'Items assigned to the person and done. When a story has tasks, the tasks are counted and not the story as well.' },
  { name: 'estimatedHours', title: 'Estimated hours finished', explanation: 'The original estimates of those items, added up. This is planned time, not time spent.' },
  { name: 'pullRequestsRaised', title: 'Pull requests raised', explanation: 'All pull requests the person opened in these sprints, whatever became of them.' },
  { name: 'pullRequestsMerged', title: 'Pull requests merged', explanation: 'The ones that were merged.' }
];

const DAY: Intl.DateTimeFormatOptions = { day: 'numeric', month: 'short', year: 'numeric', timeZone: 'UTC' };

export function escapeHtml(text: string): string {
  return text.replace(/[&<>"']/g, character => `&#${character.charCodeAt(0)};`);
}

export function ordinal(position: number): string {
  const lastTwo = position % 100;
  const suffix = lastTwo >= 11 && lastTwo <= 13 ? 'th' : (['th', 'st', 'nd', 'rd'][position % 10] ?? 'th');
  return `${position}${suffix}`;
}

export function percent(part: number, whole: number): number {
  return whole > 0 ? Math.round((part / whole) * 100) : 0;
}

export function finishedPerHundredHours({ finished, context }: DeveloperFigures): number | null {
  return context.capacityHours > 0 ? Math.round((finished.value / context.capacityHours) * 1000) / 10 : null;
}

export function periodLabel({ sprints }: DeveloperReport): string {
  const first = sprints[0].name;
  const last = sprints[sprints.length - 1].name;
  return first === last ? first : `${first} to ${last}`;
}

export function fileNameOf(report: DeveloperReport, audience: Audience, extension: string): string {
  const period = periodLabel(report).replace(/[^\p{L}\p{N}]+/gu, '-').slice(0, 80);
  return `${audience === 'management' ? 'Squad-results' : 'Developer-report'}_${period}_${report.generatedAtUtc.slice(0, 10)}.${extension}`;
}

/** What somebody would notice first. Only facts, no judgement. */
export function observations(report: DeveloperReport): string[] {
  const { developers } = report;
  const total = (value: (developer: DeveloperFigures) => number) => developers.reduce((sum, developer) => sum + value(developer), 0);

  const finished = total(developer => developer.finished.value);
  const raised = total(developer => developer.pullRequestsRaised.value);
  const merged = total(developer => developer.pullRequestsMerged.value);
  const reviews = total(developer => developer.context.reviewsGiven);
  const stories = total(developer => developer.context.storiesAndBugsFinished);
  const bugfixes = total(developer => developer.context.neededBugfix);
  const found: string[] = [];

  if (finished > 0) {
    found.push(`The squad finished <b>${finished}</b> work items with <b>${format(total(developer => developer.estimatedHours.value))}</b> estimated hours.`);
  }
  if (raised > 0) {
    found.push(`<b>${percent(merged, raised)}%</b> of the pull requests were merged (${merged} of ${raised}).`);
  }
  if (developers.length > 2 && finished > 0) {
    const [first, second] = [...developers].sort((left, right) => right.finished.value - left.finished.value);
    found.push(`${escapeHtml(first.name)} and ${escapeHtml(second.name)} finished <b>${percent(first.finished.value + second.finished.value, finished)}%</b> of all items. That is also how much depends on them when they are away.`);
  }
  if (developers.length > 2 && reviews > 0) {
    const reviewer = [...developers].sort((left, right) => right.context.reviewsGiven - left.context.reviewsGiven)[0];
    found.push(`${escapeHtml(reviewer.name)} did <b>${percent(reviewer.context.reviewsGiven, reviews)}%</b> of the reviews by developers. The other figures do not show that work.`);
  }
  if (stories > 0) {
    found.push(`<b>${percent(bugfixes, stories)}%</b> of the finished stories and bugs got a bug report afterwards (${bugfixes} of ${stories}).`);
  }

  return found;
}

/** The same for the squad as a whole, without names. */
export function squadObservations({ squad }: DeveloperReport): string[] {
  const { overall, earlier, later } = squad;
  const found = [
    `The squad delivered <b>${count(overall.storiesDelivered, 'user story', 'user stories')}</b> and fixed <b>${count(overall.bugsFixed, 'bug')}</b>${overall.deliveredPercent === null ? '' : `, which is <b>${overall.deliveredPercent}%</b> of the points it had planned`}.`
  ];

  if (overall.leadTimeDays !== null) {
    found.push(`Half of what was asked for was ready within <b>${count(overall.leadTimeDays, 'day')}</b>.`);
  }
  if (earlier?.leadTimeDays && later?.leadTimeDays && Math.abs(later.leadTimeDays - earlier.leadTimeDays) >= 1) {
    const difference = Math.round(Math.abs(later.leadTimeDays - earlier.leadTimeDays) * 10) / 10;
    found.push(`At the end of the period it took ${count(difference, 'day')} ${later.leadTimeDays < earlier.leadTimeDays ? 'less' : 'more'} than at the beginning.`);
  }
  if (overall.storiesDelivered + overall.bugsFixed > 0) {
    found.push(overall.bugsFromProduction === 0 ? 'No bugs came from production.' : `<b>${count(overall.bugsFromProduction, 'bug')}</b> came from production.`);
  }

  return found;
}

export function buildReportDocument(report: DeveloperReport, audience: Audience = 'scrum-master', theme: 'light' | 'dark' = 'light'): string {
  const title = titleOf(report, audience);

  return `<!doctype html>
<html lang="en" data-theme="${theme}">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>${title}</title>
<style>${STYLES}</style>
</head>
<body>
<main>
${header(report, title)}
${inShort([...squadObservations(report), ...(audience === 'management' ? [] : observations(report))])}
${keyFigures(report)}
${sprintBySprint(report)}
${audience === 'management' ? '' : aboutDevelopers(report)}
${delivered(report, audience === 'management')}
${audience === 'management' ? howResultsAreCounted(report) : howItIsCounted(report)}
</main>
</body>
</html>`;
}

function titleOf(report: DeveloperReport, audience: Audience): string {
  return `${audience === 'management' ? 'Squad results' : 'Developer output'}: ${escapeHtml(periodLabel(report))}`;
}

function aboutDevelopers(report: DeveloperReport): string {
  const { developers } = report;
  if (developers.length === 0) return '<p class="empty">There are no developers in this squad yet.</p>';

  return `${overallOrder(report, developers.filter(developer => developer.position !== null), developers.filter(developer => developer.position === null))}
${eachMeasure(developers)}
${perSprint(report)}
${contextTable(report)}
${statesTable('User stories worked on', developers, developer => developer.stories)}
${statesTable('Bugs worked on', developers, developer => developer.bugs)}
${countedItems(developers)}`;
}

interface KeyFigureText {
  label: string;
  explanation: string;
  value: (figures: SquadFigures) => number | null;
  show: (value: number, figures: SquadFigures) => string;
  better?: 'higher' | 'lower';
}

const KEY_FIGURES: KeyFigureText[] = [
  { label: 'Planned work delivered', explanation: 'Story points done, of those planned at the start', value: figures => figures.deliveredPercent, show: value => `${value}%`, better: 'higher' },
  { label: 'User stories', explanation: 'New things users can do', value: figures => figures.storiesDelivered, show: format, better: 'higher' },
  { label: 'Bugs fixed', explanation: 'Found before and after the release', value: figures => figures.bugsFixed, show: format },
  { label: 'From request to done', explanation: 'Half of the stories and bugs took less', value: figures => figures.leadTimeDays, show: value => count(value, 'day'), better: 'lower' },
  { label: 'Time in work', explanation: 'Working hours from start to done, half took less', value: figures => figures.cycleTimeHours, show: value => `${format(value)} h`, better: 'lower' },
  { label: 'Wait for a review', explanation: 'Working hours on average', value: figures => figures.reviewWaitHours, show: value => `${format(value)} h`, better: 'lower' },
  { label: 'Bugs from production', explanation: 'Found by users', value: figures => figures.bugsFromProduction, show: format, better: 'lower' },
  { label: 'Blockers solved in time', explanation: 'Within the hours the squad agreed on', value: figures => figures.blockersTotal === 0 ? null : figures.blockersInTime, show: (value, figures) => `${value} of ${figures.blockersTotal}` }
];

function keyFigures({ squad }: DeveloperReport): string {
  const cards = KEY_FIGURES.map(({ label, explanation, value, show, better }) => {
    const current = value(squad.overall);
    return `<div class="figure"><h3>${label}</h3><p class="big">${current === null ? '–' : show(current, squad.overall)}</p><p>${current === null ? 'No data' : explanation}</p>${better ? change(squad.earlier && value(squad.earlier), squad.later && value(squad.later), better) : ''}</div>`;
  });

  return `<section><h2>Key figures</h2><p>${squad.earlier ? 'Of all sprints that have ended. The last line compares the sprints at the end with as many at the beginning.' : 'Of the sprints in this report.'}</p><div class="figures">${cards.join('')}</div></section>`;
}

function change(before: number | null, after: number | null, better: 'higher' | 'lower'): string {
  if (before === null || after === null) return '';
  // A small difference is chance.
  if (Math.abs(after - before) <= before * 0.1) return '<p class="change">About the same</p>';
  const isBetter = after > before === (better === 'higher');
  return `<p class="change ${isBetter ? 'better' : 'worse'}">${after > before ? '▲' : '▼'} ${format(before)} to ${format(after)}, ${isBetter ? 'better' : 'worse'}</p>`;
}

function sprintBySprint({ squad, runningSprint }: DeveloperReport): string {
  const top = Math.max(...squad.sprints.flatMap(sprint => [sprint.committedPoints, sprint.deliveredPoints]));
  const rows = squad.sprints.map(sprint => `<tr>
    <th scope="row">${escapeHtml(sprint.name)}${sprint.name === runningSprint ? ' <small>running</small>' : ''}</th>
    <td class="goal">${escapeHtml(sprint.goal || '–')}</td>
    <td class="measure"><span class="value">${sprint.deliveredPoints}</span> <span class="position">of ${sprint.committedPoints || '–'} planned</span>${bar(sprint.deliveredPoints, top)}<span class="bar planned"><span style="width:${percent(sprint.committedPoints, top)}%"></span></span></td>
    <td>${sprint.committedPoints > 0 ? `${percent(sprint.deliveredPoints, sprint.committedPoints)}%` : '–'}</td>
    <td>${sprint.storiesDelivered}</td>
    <td>${sprint.bugsFixed}</td>
  </tr>`);

  return `<section>
  <h2>Sprint by sprint</h2>
  <p>The upper bar is what was delivered and the lower one what was planned, in story points.</p>
  <div class="scroll"><table>
    <thead><tr><th scope="col">Sprint</th><th scope="col">Goal</th><th scope="col">Story points</th><th scope="col">Delivered</th><th scope="col">Stories</th><th scope="col">Bugs</th></tr></thead>
    <tbody>${rows.join('')}</tbody>
  </table></div>
</section>`;
}

function delivered({ squad, sprints }: DeveloperReport, isOpen: boolean): string {
  const lists = [...sprints].reverse().map(({ name }) => ({ name, items: squad.delivered.filter(item => item.sprint === name) })).filter(({ items }) => items.length > 0);
  if (lists.length === 0) return '';

  return `<section class="long">
  <h2>What was delivered</h2>
  <p>Every story and bug that was finished, the latest sprint first.</p>
  ${lists.map(({ name, items }) => `<details${isOpen ? ' open' : ''}><summary>${escapeHtml(name)} <small>${count(items.length, 'item')}</small></summary>
  <ul class="delivered">${items.map(item => `<li><span class="kind">${item.type === 'Bug' ? 'Bug' : 'Story'}</span> ${item.title === item.key ? '' : `${escapeHtml(item.title)} `}<small>${escapeHtml(item.key)}${item.completedAtUtc ? `, ${day(item.completedAtUtc)}` : ''}</small></li>`).join('')}</ul></details>`).join('')}
</section>`;
}

function howResultsAreCounted(report: DeveloperReport): string {
  return `<footer>
  <h2>How it is counted</h2>
  <ul>
    <li><b>Planned work.</b> Points are an estimate of effort by the squad itself. They cannot be compared with those of another squad.</li>
    <li><b>From request to done.</b> From the day something was written down until it was finished, including the time it waited for its turn.</li>
    <li><b>Middle value.</b> The times are medians, so a single item that waited for months does not change them.</li>
    ${report.runningSprint ? `<li><b>Running sprint.</b> ${escapeHtml(report.runningSprint)} is listed up to ${day(report.lastDay)}, and is not part of the key figures${report.sprints.length === 1 ? ' of a longer period' : ''}.</li>` : ''}
    <li><b>Source.</b> ${sourceOf(report)}. Created on ${day(report.generatedAtUtc)}.</li>
  </ul>
</footer>`;
}

function sourceOf({ lastSyncedAtUtc }: DeveloperReport): string {
  return lastSyncedAtUtc
    ? `ScrumPulse, last synced with the board on ${day(lastSyncedAtUtc)}`
    : 'ScrumPulse, from work items that were entered by hand';
}

function count(amount: number, one: string, many = `${one}s`): string {
  return `${format(amount)} ${amount === 1 ? one : many}`;
}

function header(report: DeveloperReport, title: string): string {
  const completed = report.sprints.length - (report.runningSprint ? 1 : 0);
  const sprints = `${completed} completed sprint${completed === 1 ? '' : 's'}${report.runningSprint ? ` and ${escapeHtml(report.runningSprint)}, which is still running` : ''}`;

  return `<header>
  <p class="eyebrow">${escapeHtml(report.squadName)}</p>
  <h1>${title}</h1>
  <p class="lead">${sprints}. ${day(report.firstDay)} to ${day(report.lastDay)}.</p>
</header>`;
}

function inShort(lines: string[]): string {
  return `<section class="summary"><h2>In short</h2><ul>${lines.map(line => `<li>${line}</li>`).join('')}</ul></section>`;
}

function overallOrder(report: DeveloperReport, ranked: DeveloperFigures[], unranked: DeveloperFigures[]): string {
  const rows = ranked.map(developer => `<tr>
    <td class="rank">${developer.position}</td>
    <th scope="row">${escapeHtml(developer.name)}</th>
    ${MEASURES.map(({ name }) => measureCell(developer[name], highest(ranked, name))).join('')}
  </tr>`);

  return `<section>
  <h2>Overall order</h2>
  <p>The average of the four positions. After a tie, whoever finished more items comes first. The highest value in each column is marked.</p>
  ${ranked.length === 0 ? '<p class="empty">Nobody was there for at least half of the sprints.</p>' : `<div class="scroll"><table>
    <thead><tr><th scope="col" class="rank">#</th><th scope="col">Developer</th>${MEASURES.map(({ title }) => `<th scope="col">${title}</th>`).join('')}</tr></thead>
    <tbody>${rows.join('')}</tbody>
  </table></div>`}
  ${unranked.length === 0 ? '' : `<p class="note">Without a position, because they worked in fewer than half of the ${report.sprints.length} sprints: ${unranked.map(({ name }) => escapeHtml(name)).join(', ')}.</p>`}
</section>`;
}

function measureCell({ value, position }: Measure, top: number): string {
  return `<td class="measure${position === 1 && value > 0 ? ' top' : ''}"><span class="value">${format(value)}</span> <span class="position">${ordinal(position!)}</span>${bar(value, top)}</td>`;
}

function eachMeasure(developers: DeveloperFigures[]): string {
  const cards = MEASURES.map(({ name, title, explanation }) => {
    const top = highest(developers, name);
    const rows = [...developers]
      .sort((left, right) => right[name].value - left[name].value)
      .map(developer => `<div class="row"><dt>${escapeHtml(developer.name)}</dt><dd>${bar(developer[name].value, top)}<span class="value">${format(developer[name].value)}</span></dd></div>`);
    return `<article><h3>${title}</h3><p>${explanation}</p><dl>${rows.join('')}</dl></article>`;
  });

  return `<section><h2>Each measure, highest to lowest</h2><div class="cards">${cards.join('')}</div></section>`;
}

function perSprint({ sprints, developers, runningSprint }: DeveloperReport): string {
  const top = Math.max(...developers.flatMap(developer => developer.finishedPerSprint));
  const cell = (count: number) => {
    const shade = top > 0 ? Math.round((count / top) * 70) : 0;
    return `<td class="heat"${shade > 0 ? ` style="background:color-mix(in srgb, var(--accent) ${shade}%, transparent)"` : ''}>${count}</td>`;
  };

  return `<section>
  <h2>Finished items per sprint</h2>
  <p>A darker cell means more items. A light one is a reason to ask, not an answer: leave, a large story or helping others all look the same here.</p>
  <div class="scroll"><table>
    <thead><tr><th scope="col">Developer</th>${sprints.map(({ name }) => `<th scope="col">${escapeHtml(name)}${name === runningSprint ? ' (running)' : ''}</th>`).join('')}</tr></thead>
    <tbody>${developers.map(developer => `<tr><th scope="row">${escapeHtml(developer.name)}</th>${developer.finishedPerSprint.map(cell).join('')}</tr>`).join('')}</tbody>
  </table></div>
</section>`;
}

function contextTable({ developers, sprints }: DeveloperReport): string {
  const row = (developer: DeveloperFigures) => {
    const { context } = developer;
    const bugfixes = context.storiesAndBugsFinished === 0
      ? '–'
      : `${context.neededBugfix} of ${context.storiesAndBugsFinished} <small>${percent(context.neededBugfix, context.storiesAndBugsFinished)}%</small>`;
    return [
      `${context.sprintsActive} of ${sprints.length}`,
      `${format(context.capacityHours)} h${context.leaveDays > 0 ? ` <small>${format(context.leaveDays)} days off</small>` : ''}`,
      optional(finishedPerHundredHours(developer)),
      `${context.storiesAndBugsFinished}`,
      bugfixes,
      `${context.pullRequestsOpen} open, ${context.pullRequestsAbandoned} abandoned`,
      `${context.reviewsGiven}`,
      optional(context.reviewWaitHours, ' h'),
      optional(context.cycleTimeHours, ' h'),
      `${context.kudosReceived}`
    ];
  };

  return table(
    'Context for each developer',
    'Read this before comparing anybody. Somebody with half the capacity or most of the reviews cannot have the same totals.',
    ['Sprints worked in', 'Capacity after leave', 'Items per 100 h', 'Stories and bugs finished', 'Got a bug report afterwards', 'Pull requests not merged', 'Reviews given', 'Wait for a review', 'Median time per item', 'Kudos'],
    developers,
    row
  );
}

function statesTable(title: string, developers: DeveloperFigures[], states: (developer: DeveloperFigures) => ItemStates): string {
  return table(
    title,
    'Each one once per person, also when they only did a task of it. The state is the latest known one.',
    ['Total', 'Done', 'Testing', 'In progress', 'Not started', 'Removed'],
    developers,
    developer => {
      const { total, done, testing, inProgress, notStarted, removed } = states(developer);
      return [total, done, testing, inProgress, notStarted, removed].map(String);
    }
  );
}

function table(title: string, explanation: string, columns: string[], developers: DeveloperFigures[], cells: (developer: DeveloperFigures) => string[]): string {
  return `<section>
  <h2>${title}</h2>
  <p>${explanation}</p>
  <div class="scroll"><table>
    <thead><tr><th scope="col">Developer</th>${columns.map(column => `<th scope="col">${column}</th>`).join('')}</tr></thead>
    <tbody>${developers.map(developer => `<tr><th scope="row">${escapeHtml(developer.name)}</th>${cells(developer).map(cell => `<td>${cell}</td>`).join('')}</tr>`).join('')}</tbody>
  </table></div>
</section>`;
}

function countedItems(developers: DeveloperFigures[]): string {
  const row = (item: ReportItem) => `<tr${item.carriedInto ? ' class="left-out"' : ''}>
    <td>${escapeHtml(item.key)}</td>
    <td>${item.title === item.key ? '' : escapeHtml(item.title)}${item.carriedInto ? ` <small>Not counted, continued as ${escapeHtml(item.carriedInto)}</small>` : ''}</td>
    <td>${escapeHtml(item.parentKey ?? '–')}</td>
    <td>${escapeHtml(item.sprint)}</td>
    <td>${item.completedAtUtc ? day(item.completedAtUtc) : '–'}</td>
    <td>${optional(item.estimatedHours, ' h')}</td>
  </tr>`;

  return `<section>
  <h2>The items behind the figures</h2>
  <p>Open a name to check every item that was counted.</p>
  ${developers.map(developer => `<details><summary>${escapeHtml(developer.name)} <small>${developer.items.length} item${developer.items.length === 1 ? '' : 's'}</small></summary>
  ${developer.items.length === 0 ? '<p class="empty">Nothing was finished.</p>' : `<div class="scroll"><table class="items">
    <thead><tr><th scope="col">Key</th><th scope="col">Title</th><th scope="col">Part of</th><th scope="col">Sprint</th><th scope="col">Done on</th><th scope="col">Estimate</th></tr></thead>
    <tbody>${developer.items.map(row).join('')}</tbody>
  </table></div>`}</details>`).join('')}
</section>`;
}

function howItIsCounted(report: DeveloperReport): string {
  return `<footer>
  <h2>How it is counted</h2>
  <ul>
    <li><b>These are totals, not a judgement.</b> They do not show how hard something was, who helped whom or how good the code is. Use them to ask questions, not to grade people.</li>
    <li><b>Who is included.</b> Everybody with the role Developer. Testers, product owners and Scrum Masters are left out, because this is not what they do.</li>
    <li><b>Copies.</b> An item that was closed on the last day of a sprint and created again in the next one, with the same title and parent, is counted once. ${report.carriedOver === 0 ? 'There were none.' : `${report.carriedOver} ${report.carriedOver === 1 ? 'was' : 'were'} left out.`}</li>
    <li><b>Estimates.</b> ${report.withoutEstimate === 0 ? 'Every counted item has one.' : `${report.withoutEstimate} counted item${report.withoutEstimate === 1 ? ' has' : 's have'} none and add${report.withoutEstimate === 1 ? 's' : ''} no hours.`}</li>
    <li><b>Capacity.</b> Working days without public holidays and approved leave, times the working hours of the sprint, for the sprints somebody worked in.</li>
    <li><b>Bug reports afterwards.</b> A bug that belongs to the story and was created after the person finished it. Somebody else may have caused it.</li>
    ${report.runningSprint ? `<li><b>Latest figures.</b> ${escapeHtml(report.runningSprint)} is counted up to ${day(report.lastDay)}, so its figures still change.</li>` : ''}
    <li><b>Source.</b> ${sourceOf(report)}. Created on ${day(report.generatedAtUtc)}.</li>
  </ul>
</footer>`;
}

function highest(developers: DeveloperFigures[], name: MeasureName): number {
  return Math.max(...developers.map(developer => developer[name].value));
}

function bar(value: number, top: number): string {
  return `<span class="bar"><span style="width:${percent(value, top)}%"></span></span>`;
}

function format(value: number): string {
  return value.toLocaleString('en-GB', { maximumFractionDigits: 1 });
}

function optional(value: number | null, unit = ''): string {
  return value === null ? '–' : `${format(value)}${unit}`;
}

function day(date: string): string {
  return new Date(date).toLocaleDateString('en-GB', DAY);
}

const STYLES = `
:root{--paper:#fff;--ink:#17202e;--soft:#5a6678;--line:#e1e6ee;--panel:#f6f8fb;--accent:#4f46e5;--mark:#eceafd;--good:#047857;--bad:#b91c1c}
[data-theme=dark]{--paper:#0f1623;--ink:#eef2f8;--soft:#a3b0c4;--line:#273246;--panel:#161f2f;--accent:#818cf8;--mark:#262a52;--good:#6ee7b7;--bad:#fca5a5}
*{box-sizing:border-box}
body{margin:0;background:var(--paper);color:var(--ink);font:15px/1.55 system-ui,-apple-system,"Segoe UI",Roboto,sans-serif}
main{max-width:1180px;margin:0 auto;padding:40px 32px 48px}
h1{font-size:30px;line-height:1.2;margin:4px 0 8px;letter-spacing:-.02em}
h2{font-size:20px;margin:0 0 4px}
h3{font-size:16px;margin:0}
p{margin:0 0 14px;color:var(--soft);max-width:80ch}
.eyebrow{margin:0;color:var(--accent);font-weight:700}
.lead{font-size:16px}
section,footer{margin-top:36px}
.summary{background:var(--panel);border-left:4px solid var(--accent);padding:18px 22px;border-radius:0 10px 10px 0}
ul{margin:8px 0 0;padding-left:20px}
li{margin:5px 0;max-width:95ch}
.scroll{overflow-x:auto}
table{border-collapse:collapse;width:100%;font-variant-numeric:tabular-nums}
th,td{padding:10px 12px;border-bottom:1px solid var(--line);text-align:left;vertical-align:top}
thead th{font-size:13px;color:var(--soft);vertical-align:bottom;border-bottom:2px solid var(--line)}
tbody th{white-space:nowrap}
.rank{width:36px;color:var(--soft);font-weight:700}
.measure{min-width:130px}
.top{background:var(--mark)}
.value{font-weight:700}
.position,small{color:var(--soft);font-size:12.5px;font-weight:400}
.bar{display:block;height:6px;margin-top:6px;border-radius:3px;background:var(--line);overflow:hidden}
.bar span{display:block;height:100%;border-radius:3px;background:var(--accent)}
.cards{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,430px),1fr));gap:18px;margin-top:14px}
article{border:1px solid var(--line);border-radius:12px;padding:18px 20px;break-inside:avoid}
article p{font-size:13.5px;margin:4px 0 12px}
dl{margin:0}
.row{display:grid;grid-template-columns:130px 1fr;gap:12px;align-items:center;padding:4px 0}
dt{overflow:hidden;text-overflow:ellipsis;white-space:nowrap}
dd{margin:0;display:grid;grid-template-columns:1fr 56px;gap:10px;align-items:center;text-align:right}
dd .bar{height:12px;margin:0;border-radius:6px}
.figures{display:grid;grid-template-columns:repeat(auto-fill,minmax(230px,1fr));gap:14px}
.figure{border:1px solid var(--line);border-top:4px solid var(--accent);border-radius:12px;padding:14px 16px;break-inside:avoid}
.figure h3{font-size:14px}
.figure p{margin:0;font-size:13px}
.figure .big{font-size:30px;font-weight:700;line-height:1.3;color:var(--ink);letter-spacing:-.02em}
.figure .change{margin-top:6px;font-weight:600}
.change.better{color:var(--good)}
.change.worse{color:var(--bad)}
.goal{min-width:180px;max-width:320px}
.planned{margin-top:3px}
.planned span{background:var(--soft);opacity:.6}
.delivered{list-style:none;padding:0 0 12px;columns:360px;column-gap:32px}
.delivered li{margin:0;padding:3px 0;break-inside:avoid}
.kind{display:inline-block;min-width:48px;font-size:12.5px;font-weight:600;color:var(--accent)}
.heat{text-align:center}
.note,.empty{margin-top:12px}
details{border:1px solid var(--line);border-radius:10px;margin-top:10px;padding:0 14px}
summary{cursor:pointer;font-weight:600;padding:12px 0}
.items{font-size:13.5px;margin-bottom:12px}
.left-out td{color:var(--soft)}
footer{border-top:2px solid var(--line);padding-top:24px}
@media (max-width:600px){main{padding:24px 16px}h1{font-size:24px}.row{grid-template-columns:96px 1fr}}
@media print{
:root,[data-theme=dark]{--paper:#fff;--ink:#17202e;--soft:#5a6678;--line:#d5dbe5;--panel:#f6f8fb;--accent:#4f46e5;--mark:#eceafd;--good:#047857;--bad:#b91c1c}
@page{size:A4 landscape;margin:12mm}
body{font-size:11px;print-color-adjust:exact;-webkit-print-color-adjust:exact}
main{max-width:none;padding:0}section{break-inside:avoid}.long{break-inside:auto}.scroll{overflow:visible}th,td{padding:5px 7px}.measure{min-width:0}
}`;
