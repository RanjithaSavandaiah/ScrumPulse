import { exampleImport } from './example-import';
import { maskImport } from './mask-import';
import { readCsv, writeCsv } from './csv';

const ANNA = { id: 'm1', name: 'Anna Berg', email: 'anna.berg@example.com' };
const DEVELOPER_2 = { id: 'm2', name: 'Developer 2', email: '' };
const SPRINTS = [{ id: 's1', name: 'Sprint 7' }];

function mask(kind: 'work-items' | 'pull-requests', text: string, chosenMembers: Record<string, string> = {}) {
  return maskImport(text, { kind, members: [ANNA, DEVELOPER_2] as never, sprints: SPRINTS as never, chosenMembers });
}

const column = (rows: string[][], name: string) => rows.slice(1).map(row => row[rows[0].indexOf(name)]);

describe('maskImport', () => {
  it('sends nothing readable from a work item export', () => {
    const { rows, columnsLeftOut, columnsMissing, sprintsLeftOut, problem } = mask('work-items', [
      '\uFEFFID,Work Item Type,Title,State,Assigned To,Iteration Path,Area Path,Tags,Description,Story Points,Created Date,Problem Statement',
      '101,Bug,"Contoso payroll, ""wrong"" tax",Active,Anna Berg <anna.berg@contoso.com>,Contoso\\Team\\Sprint 7,Contoso\\Tax,vip,"Call Eve\nat 555",5,2026-10-01T09:00:00Z,secret',
      '102,Task,Login for Contoso,Closed,Eve Stone <eve@contoso.com>,Contoso,Contoso\\Tax,,,Contoso,Contoso 5,'
    ].join('\r\n'));

    expect(problem).toBeNull();
    expect(rows).toEqual([
      ['ID', 'Title', 'Work Item Type', 'State', 'Assigned To', 'Iteration Path', 'Story Points', 'Created Date'],
      ['101', 'Work item 101', 'Bug', 'Active', 'Anna Berg', 'Sprint 7', '5', '2026-10-01T09:00:00Z'],
      ['102', 'Work item 102', 'Task', 'Closed', 'E.S.', '', '', '']
    ]);
    expect(columnsLeftOut).toEqual(['Area Path', 'Tags', 'Description', 'Problem Statement']);
    expect(columnsMissing.map(({ name }) => name)).toEqual(['Original Estimate', 'Parent', 'Priority', 'Activated Date', 'Closed Date']);
    expect(sprintsLeftOut).toEqual(['Contoso']);
    expect(writeCsv(rows)).not.toMatch(/contoso|eve|stone|555|secret|@/i);
  });

  it('sends nothing readable from a pull request file', () => {
    const { rows, columnsLeftOut } = mask('pull-requests', [
      'PR Number,Title,Author,Reviewer,Sprint,Total Comments,Status,URL,Review Summary,Created Date',
      'contoso/payroll#501,Contoso tax,anna.berg@contoso.com,Eve,Sprint 7,4,Merged,https://dev.azure.com/contoso,Ask Contoso,12 Oct 2026 3:15 PM',
      ',No number,Anna Berg,,,,,,,'
    ].join('\n'));

    expect(rows).toEqual([
      ['PR Number', 'Title', 'Author', 'Reviewer', 'Sprint', 'Total Comments', 'Status', 'Created Date'],
      ['501', 'Pull request 501', 'Anna Berg', 'E.', 'Sprint 7', '4', 'Merged', '12 Oct 2026 3:15 PM'],
      ['', 'Pull request', 'Anna Berg', '', '', '', '', '']
    ]);
    expect(columnsLeftOut).toEqual(['URL', 'Review Summary']);
  });

  it('sends a person by the roster name that was chosen, and forgets members who left', () => {
    const file = 'ID,Assigned To\n1,Eve Stone\n2,<mallory@contoso.com>\n3,EVE STONE\n';

    const chosen = mask('work-items', file, { 'eve stone': 'm2', 'mallory@contoso.com': 'left' });

    expect(column(chosen.rows, 'Assigned To')).toEqual(['Developer 2', 'M.', 'Developer 2']);
    expect(chosen.unknownPeople).toEqual([
      { key: 'eve stone', label: 'Eve Stone', sentAs: 'Developer 2', memberId: 'm2' },
      { key: 'mallory@contoso.com', label: 'mallory@contoso.com', sentAs: 'M.', memberId: null }
    ]);
  });

  it('writes initials whatever way a name is written', () => {
    const names = ['Eve Stone', '"Stone, Eve"', 'eve.stone@contoso.com', 'Åsa de Vries (Contractor)', 'Jean-Luc Picard', '123'];
    const sent = names.map(name => column(mask('work-items', `ID,Assigned To\n1,${name}`).rows, 'Assigned To')[0]);

    expect(sent).toEqual(['E.S.', 'E.S.', 'E.S.', 'Å.D.V.', 'J.L.P.', '?']);
  });

  it('keeps two people with the same initials apart', () => {
    const { rows } = mask('work-items', 'ID,Assigned To\n1,Eve Stone\n2,Ed Smith\n3,eve stone\n');

    expect(column(rows, 'Assigned To')).toEqual(['E.S.', 'E.S.2', 'E.S.']);
  });

  it('finds a roster member who is listed by initials, unless two people could be meant', () => {
    const members = [{ id: 'm3', name: 'ES', email: '' }, { id: 'm4', name: 'Al', email: '' }] as never;
    const people = (names: string) => maskImport(`ID,Assigned To\n${names}`, { kind: 'work-items', members, sprints: [], chosenMembers: {} }).unknownPeople.map(person => person.sentAs);

    expect(people('1,Eve Stone\n2,Anna Lind')).toEqual(['ES', 'A.L.']);
    expect(people('1,Eve Stone\n2,Ed Smith')).toEqual(['E.S.', 'E.S.2']);
  });

  it('keeps carried work recognisable without its title', () => {
    const { rows } = mask('work-items', 'ID,Title,Parent\n1,Build login,9\n2,build  LOGIN,9\n3,Build login,8\n4,,9\n');

    expect(column(rows, 'Title')).toEqual(['Work item 1', 'Work item 1', 'Work item 3', '']);
  });

  it('knows the full column names of Azure DevOps', () => {
    const { rows } = mask('work-items', 'System.Id,Microsoft.VSTS.Scheduling.StoryPoints,Microsoft.VSTS.Common.ClosedDate\n1,"2,5",31-12-2025 14:00\n');

    expect(rows).toEqual([['ID', 'Story Points', 'Closed Date'], ['1', '2,5', '31-12-2025 14:00']]);
  });

  it('lets no words through as a date', () => {
    const { rows } = mask('work-items', 'ID,Created Date\n1,Marketing 5\n2,May be 5\n3,Contoso\n4,1 May 2026\n');

    expect(column(rows, 'Created Date')).toEqual(['', '', '', '1 May 2026']);
  });

  it('refuses a file it cannot read, so nothing is sent', () => {
    expect(mask('work-items', 'Title,State\nContoso,Active').problem).toContain('no ID column');
    expect(mask('work-items', '')).toEqual(jasmine.objectContaining({ rows: [], problem: jasmine.stringContaining('no ID column') }));
    expect(mask('pull-requests', 'PR,Title\n1,Contoso').problem).toContain('no Author column');
  });
});

describe('CSV', () => {
  it('reads back what it writes', () => {
    const rows = [['a', 'b,c'], ['say "hi"', 'two\nlines'], ['', 'x']];
    expect(readCsv(writeCsv(rows))).toEqual(rows);
  });
});

describe('exampleImport', () => {
  for (const kind of ['work-items', 'pull-requests'] as const) {
    it(`has every column of ${kind}, and shows what stays on the computer`, async () => {
      const members = [{ ...ANNA, role: 'Developer' }, { id: 'm3', name: 'Lead', role: 'ScrumMaster' }] as never;
      const sprints = [{ ...SPRINTS[0], isActive: true }] as never;
      const text = await exampleImport(kind, members, sprints).text();
      const { rows, columnsMissing, columnsLeftOut, unknownPeople } = maskImport(text, { kind, members, sprints, chosenMembers: {} });

      expect(columnsMissing).toEqual([]);
      expect(columnsLeftOut.length).toBe(2);
      expect(unknownPeople.map(({ sentAs }) => sentAs)).toEqual(['L.']);
      expect(rows.flat()).toContain('Sprint 7');
      expect(writeCsv(rows)).not.toMatch(/contoso|smith|password|10\.0/i);
    });
  }

  it('also works for a squad without people and sprints', async () => {
    expect(await exampleImport('work-items', [], []).text()).toContain('Anna Berg');
  });
});
