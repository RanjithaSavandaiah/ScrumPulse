import { DeveloperReport, ReportItem } from '../../core/models/scrum.models';
import { figures, report, squad, squadFigures } from './report-data.spec';
import { Audience, buildReportDocument, fileNameOf, observations, ordinal, periodLabel, squadObservations } from './report-document';
import { buildSheets } from './report-workbook';

const item = (change: Partial<ReportItem> = {}): ReportItem => ({
  key: 'SP-1', title: 'Login', type: 'TaskPbi', sprint: 'Sprint 1', estimatedHours: 4, completedAtUtc: '2026-03-05T10:00:00Z', parentKey: 'SP-0', carriedInto: null, ...change
});

const open = (data: DeveloperReport, audience?: Audience, theme?: 'dark') => new DOMParser().parseFromString(buildReportDocument(data, audience, theme), 'text/html');
const texts = (page: ParentNode, selector: string) => [...page.querySelectorAll(selector)].map(element => element.textContent!.replace(/\s+/g, ' ').trim());
const section = (page: Document, title: string) => [...page.querySelectorAll('section')].find(part => part.querySelector('h2')?.textContent === title)!;

describe('Developer report document', () => {
  it('ranks the developers and marks the highest values', () => {
    const order = section(open(report()), 'Overall order');

    expect(texts(order, 'tbody tr').map(row => row.slice(0, 6).trim())).toEqual(['1 Anna', '2 Bob']);
    expect(texts(order, 'tbody tr:first-child .measure')).toEqual(['6 1st', '24 1st', '4 1st', '3 1st']);
    expect(texts(order, 'tbody tr:last-child .top').length).toBe(3);
    expect(order.querySelector<HTMLElement>('tbody tr:last-child .bar span')!.style.width).toBe('50%');
  });

  it('lists people who were hardly there without a position', () => {
    const page = open(report({ developers: [figures('Eve', 9, { position: null })] }));

    expect(texts(page, '.note')).toEqual(['Without a position, because they worked in fewer than half of the 2 sprints: Eve.']);
    expect(texts(section(page, 'Overall order'), '.empty').length).toBe(1);
    expect(texts(section(page, 'Each measure, highest to lowest'), 'dt')).toContain('Eve');
  });

  it('shows the context of each developer', () => {
    const page = open(report({
      developers: [
        figures('Anna', 6, {}, { leaveDays: 2 }),
        figures('Bob', 0, {}, { capacityHours: 0, storiesAndBugsFinished: 0, neededBugfix: 0, reviewWaitHours: null })
      ]
    }));
    const rows = [...section(page, 'Context for each developer').querySelectorAll('tbody tr')].map(row => texts(row, 'td'));

    expect(rows[0]).toEqual(['2 of 2', '80 h 2 days off', '7.5', '5', '1 of 5 20%', '1 open, 0 abandoned', '2', '4.5 h', '–', '0']);
    expect(rows[1].slice(1, 5)).toEqual(['0 h', '–', '0', '–']);
  });

  it('lists the items behind the figures and says what was left out', () => {
    const page = open(report({
      developers: [figures('Anna', 1, { items: [item(), item({ key: 'SP-2', title: 'SP-2', carriedInto: 'SP-3', parentKey: null, completedAtUtc: null, estimatedHours: null })] }), figures('Bob', 0, { items: [item()] })],
      carriedOver: 1,
      withoutEstimate: 1
    }));

    expect(texts(section(page, 'The items behind the figures'), 'summary')).toEqual(['Anna 2 items', 'Bob 1 item']);
    expect(texts(page, '.items tr:nth-child(1) td').slice(0, 6)).toEqual(['SP-1', 'Login', 'SP-0', 'Sprint 1', '5 Mar 2026', '4 h']);
    expect(texts(page, '.left-out td')).toEqual(['SP-2', 'Not counted, continued as SP-3', '–', 'Sprint 1', '–', '–']);
    expect(texts(page, 'footer')[0]).toContain('1 was left out.');
    expect(texts(page, 'footer')[0]).toContain('1 counted item has none and adds no hours.');
    expect(texts(open(report({ carriedOver: 2, withoutEstimate: 3 })), 'footer')[0]).toMatch(/2 were left out.*3 counted items have none and add no hours/);
  });

  it('says that the figures of a running sprint still change', () => {
    const running = open(report({ runningSprint: 'Sprint 2', lastSyncedAtUtc: '2026-03-26T00:00:00Z' }), 'scrum-master', 'dark');

    expect(texts(running, '.lead')[0]).toBe('1 completed sprint and Sprint 2, which is still running. 2 Mar 2026 to 27 Mar 2026.');
    expect(texts(running, 'th')).toContain('Sprint 2 (running)');
    expect(texts(running, 'footer')[0]).toContain('last synced with the board on 26 Mar 2026');
    expect(running.documentElement.dataset['theme']).toBe('dark');
    expect(texts(open(report()), '.lead')[0]).toContain('2 completed sprints.');
    expect(texts(open(report()), 'footer')[0]).toContain('entered by hand');
  });

  it('cannot be changed by what somebody typed', () => {
    const attack = '<img src=x onerror="alert(1)">';
    const page = open(report({
      squadName: attack,
      squad: squad({
        sprints: [{ name: attack, goal: attack, committedPoints: 1, deliveredPoints: 1, storiesDelivered: 1, bugsFixed: 1 }],
        delivered: [{ key: attack, title: attack + '!', type: 'Bug', sprint: attack, completedAtUtc: null }]
      }),
      runningSprint: attack,
      sprints: [{ id: 's1', name: attack, startDate: '', endDate: '' }],
      developers: [1, 2, 3].map(count => figures(attack, count, { position: count === 3 ? null : count, items: [item({ key: attack, title: 'x', parentKey: attack, sprint: attack, carriedInto: attack })] }))
    }));

    expect(page.querySelectorAll('img, script').length).toBe(0);
    expect(texts(page, '.eyebrow')).toEqual([attack]);
    expect(texts(page, '.delivered li')[0]).toContain(attack);
  });

  it('works for a squad without developers or finished work', () => {
    expect(texts(open(report({ developers: [], squad: squad({ delivered: [] }) })), '.empty')).toEqual(['There are no developers in this squad yet.']);

    const nothing = figures('Anna', 0, {}, { storiesAndBugsFinished: 0, reviewsGiven: 0 });
    nothing.pullRequestsRaised.value = nothing.pullRequestsMerged.value = 0;
    const page = open(report({ developers: [nothing] }));
    expect(texts(page, '.summary li').length).toBe(squadObservations(report()).length);
    expect(page.querySelectorAll('.top').length).toBe(0);
    expect(page.querySelector('.heat[style]')).toBeNull();
    expect(texts(page, 'details .empty')).toEqual(['Nothing was finished.']);
  });

  it('points out who the squad depends on', () => {
    const found = observations(report({ developers: [figures('Cem', 1, {}, { reviewsGiven: 6 }), figures('Anna', 6), figures('Bob', 3)] })).join('\n');

    expect(found).toContain('<b>10</b> work items with <b>40</b> estimated hours');
    expect(found).toContain('<b>75%</b> of the pull requests were merged (9 of 12)');
    expect(found).toContain('Anna and Bob finished <b>90%</b>');
    expect(found).toContain('Cem did <b>60%</b> of the reviews');
    expect(found).toContain('<b>20%</b> of the finished stories and bugs');
    expect(observations(report()).length).toBe(3);
  });

  it('names positions, periods and files', () => {
    expect([1, 2, 3, 4, 11, 12, 13, 21, 102, 111].map(ordinal)).toEqual(['1st', '2nd', '3rd', '4th', '11th', '12th', '13th', '21st', '102nd', '111th']);
    expect(periodLabel(report())).toBe('Sprint 1 to Sprint 2');
    expect(periodLabel(report({ sprints: report().sprints.slice(0, 1) }))).toBe('Sprint 1');
    expect(fileNameOf(report(), 'scrum-master', 'html')).toBe('Developer-report_Sprint-1-to-Sprint-2_2026-03-28.html');
    expect(fileNameOf(report(), 'management', 'xlsx')).toBe('Squad-results_Sprint-1-to-Sprint-2_2026-03-28.xlsx');
  });
});

describe('Squad results', () => {
  const management = (change = {}) => open(report({ squad: squad(change) }), 'management');

  it('never name a person', () => {
    const page = open(report({ runningSprint: 'Sprint 2' }), 'management');

    expect(texts(page, 'h1')).toEqual(['Squad results: Sprint 1 to Sprint 2']);
    expect(page.documentElement.textContent).not.toMatch(/Anna|Bob|Overall order/);
    expect(texts(page, 'footer')[0]).toContain('Sprint 2 is listed up to 27 Mar 2026, and is not part of the key figures.');
  });

  it('show the key figures, also without data', () => {
    const cards = (page: Document) => Object.fromEntries([...page.querySelectorAll('.figure')].map(card => [texts(card, 'h3')[0], texts(card, '.big')[0]]));

    expect(cards(management())).toEqual({
      'Planned work delivered': '90%', 'User stories': '6', 'Bugs fixed': '3', 'From request to done': '8 days', 'Time in work': '20 h', 'Wait for a review': '5 h', 'Bugs from production': '1', 'Blockers solved in time': '2 of 3'
    });
    const without = management({ overall: squadFigures({ deliveredPercent: null, leadTimeDays: null, cycleTimeHours: null, reviewWaitHours: null, blockersTotal: 0 }) });
    expect(Object.values(cards(without))).toEqual(['–', '6', '3', '–', '–', '–', '1', '–']);
  });

  it('compare the end of the period with the beginning', () => {
    const page = management({
      earlier: squadFigures({ storiesDelivered: 4, leadTimeDays: 12, reviewWaitHours: null }),
      later: squadFigures({ storiesDelivered: 2, leadTimeDays: 7, cycleTimeHours: 21 })
    });

    expect(texts(page, '.figure .change')).toEqual(['About the same', '▼ 4 to 2, worse', '▼ 12 to 7, better', 'About the same', 'About the same']);
    expect(texts(page, '.summary li')).toContain('At the end of the period it took 5 days less than at the beginning.');
  });

  it('say the most important things in sentences', () => {
    const lines = (change: object) => squadObservations(report({ squad: squad(change) })).map(line => line.replace(/<\/?b>/g, ''));

    expect(lines({})).toEqual([
      'The squad delivered 6 user stories and fixed 3 bugs, which is 90% of the points it had planned.', 'Half of what was asked for was ready within 8 days.', '1 bug came from production.'
    ]);
    expect(lines({ overall: squadFigures({ deliveredPercent: null, storiesDelivered: 1, leadTimeDays: 1, bugsFromProduction: 0 }), earlier: squadFigures({ leadTimeDays: 1 }), later: squadFigures({ leadTimeDays: 2.5 }) })).toEqual([
      'The squad delivered 1 user story and fixed 3 bugs.', 'Half of what was asked for was ready within 1 day.', 'At the end of the period it took 1.5 days more than at the beginning.', 'No bugs came from production.'
    ]);
    expect(lines({ overall: squadFigures({ storiesDelivered: 0, bugsFixed: 0, leadTimeDays: null }) }).length).toBe(1);
  });

  it('list each sprint and what was delivered in it', () => {
    const page = management();
    const rows = [...section(page, 'Sprint by sprint').querySelectorAll('tbody tr')].map(row => texts(row, 'td'));

    expect(rows).toEqual([['Pay by invoice', '10 of 20 planned', '50%', '4', '1'], ['–', '17 of – planned', '–', '2', '2']]);
    expect(texts(page, '.delivered li')).toEqual(['Story Login SP-7, 5 Mar 2026', 'Bug SP-8']);
    expect(page.querySelector('details')!.open).toBeTrue();
    expect(section(open(report()), 'What was delivered').querySelector('details')!.open).toBeFalse();
  });
});

describe('Developer report workbook', () => {
  it('separates counted items from copies', () => {
    const sheets = buildSheets(report({ developers: [figures('Anna', 1, { items: [item(), item({ key: 'SP-2', carriedInto: 'SP-3', completedAtUtc: null }), item({ key: 'SP-3', completedAtUtc: null })] })] }), 'scrum-master');

    expect(Object.keys(sheets)).toEqual(['Order', 'Context', 'Stories and bugs', 'Per sprint', 'Counted items', 'Copies left out', 'Key figures', 'Sprints', 'Delivered']);
    expect(sheets['Counted items'].map(row => (row as Record<string, unknown>)['Done on'])).toEqual(['2026-03-05', undefined]);
    expect(sheets['Copies left out']).toEqual([{ 'Developer': 'Anna', 'Key': 'SP-2', 'Title': 'Login', 'Sprint': 'Sprint 1', 'Continued as': 'SP-3' }]);
    expect(sheets['Per sprint']).toEqual([{ 'Developer': 'Anna', 'Sprint 1': 1, 'Sprint 2': 0 }]);
    expect(sheets['Order'][0]).toEqual(jasmine.objectContaining({ 'Position': 1, 'Work items finished': 1, 'Pull requests merged': 3 }));
    expect(sheets['Context'][0]).toEqual(jasmine.objectContaining({ 'Items per 100 h': 1.3, 'Got a bug report afterwards': 1 }));
    expect(sheets['Stories and bugs'][0]).toEqual(jasmine.objectContaining({ 'Stories done': 3, 'Bugs total': 2 }));
  });

  it('has no names for management', () => {
    const sheets = buildSheets(report({ squad: squad({ earlier: squadFigures({ bugsFixed: 1 }), later: squadFigures({ bugsFixed: 2 }) }) }), 'management');

    expect(Object.keys(sheets)).toEqual(['Key figures', 'Sprints', 'Delivered']);
    expect(JSON.stringify(sheets)).not.toMatch(/Anna|Bob/);
    expect(sheets['Key figures'][3]).toEqual({ 'Figure': 'Bugs fixed', 'Whole period': 3, 'At the beginning': 1, 'At the end': 2 });
    expect(sheets['Sprints'][0]).toEqual({ 'Sprint': 'Sprint 1', 'Goal': 'Pay by invoice', 'Planned points': 20, 'Delivered points': 10, 'User stories': 4, 'Bugs fixed': 1 });
    expect(sheets['Delivered'].map(row => (row as Record<string, unknown>)['Done on'])).toEqual(['2026-03-05', undefined]);
  });
});
