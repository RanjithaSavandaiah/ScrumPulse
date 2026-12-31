import { Sprint, TeamMember } from '../models/scrum.models';
import { readCsv } from './csv';

export type ImportKind = 'work-items' | 'pull-requests';

type Content = 'reference' | 'title' | 'label' | 'person' | 'sprint' | 'number' | 'date';

interface Column {
  name: string;
  /** What it is for, which is also what is missing without it. */
  use: string;
  content: Content;
  headers: string[];
}

/** Only these columns are sent. A column that is not listed here never leaves the browser. */
const COLUMNS: Record<ImportKind, Column[]> = {
  'work-items': [
    { name: 'ID', use: 'Finds the item again, so a second import updates it', content: 'reference', headers: ['id', 'workitemid'] },
    { name: 'Title', use: 'Recognises work that was carried to the next sprint. The text is masked', content: 'title', headers: ['title', 'workitemtitle', 'name'] },
    { name: 'Work Item Type', use: 'Tells stories, bugs and tasks apart', content: 'label', headers: ['workitemtype', 'type'] },
    { name: 'State', use: 'The stage. Without it, everything is in the backlog', content: 'label', headers: ['state', 'status', 'boardcolumn', 'column'] },
    { name: 'Assigned To', use: 'Whose work it is, for the developer report', content: 'person', headers: ['assignedto', 'assignee'] },
    { name: 'Iteration Path', use: 'The sprint. Its last part has to be the name of a sprint in ScrumPulse', content: 'sprint', headers: ['iterationpath', 'iteration', 'sprint'] },
    { name: 'Story Points', use: 'Velocity, and delivered against committed', content: 'number', headers: ['storypoints', 'effort', 'size'] },
    { name: 'Original Estimate', use: 'Hours in the developer report', content: 'number', headers: ['originalestimate', 'estimatedhours'] },
    { name: 'Parent', use: 'Which story a task belongs to, so work is counted once', content: 'reference', headers: ['parent', 'parentid'] },
    { name: 'Priority', use: 'How urgent it is, 1 is critical', content: 'number', headers: ['priority'] },
    { name: 'Created Date', use: 'What was added during the sprint. Without it, the day of the import counts', content: 'date', headers: ['createddate', 'created'] },
    { name: 'Activated Date', use: 'When the work started', content: 'date', headers: ['activateddate', 'startdate'] },
    { name: 'Closed Date', use: 'When it was done. With the activated date, it gives the cycle time', content: 'date', headers: ['closeddate', 'resolveddate'] }
  ],
  'pull-requests': [
    { name: 'PR Number', use: 'Finds the pull request again, so a second import updates it', content: 'reference', headers: ['prnumber', 'pr', 'pullrequest', 'id', 'number', 'pullrequestid'] },
    { name: 'Title', use: 'Replaced with the number before it is sent', content: 'title', headers: ['title', 'prtitle', 'name', 'subject'] },
    { name: 'Author', use: 'Who opened it', content: 'person', headers: ['author', 'createdby', 'creator', 'developer', 'authoremail', 'assignee'] },
    { name: 'Reviewer', use: 'Who gave the review', content: 'person', headers: ['reviewer', 'reviewedby'] },
    { name: 'Sprint', use: 'Without it, the created date decides', content: 'sprint', headers: ['sprint', 'iteration', 'sprintname', 'iterationpath'] },
    { name: 'Total Comments', use: 'How much was discussed', content: 'number', headers: ['totalcomments', 'comments', 'totalcommentscount', 'commentcount'] },
    { name: 'Actionable Comments', use: 'How many of them led to a change', content: 'number', headers: ['actionablecomments', 'actionable', 'actionablecommentscount'] },
    { name: 'Status', use: 'Merged, approved, changes requested or closed. Without it, approved', content: 'label', headers: ['status', 'reviewstatus', 'state'] },
    { name: 'Created Date', use: 'Which day and sprint it belongs to', content: 'date', headers: ['createddate', 'created', 'date'] }
  ]
};

const REQUIRED: Record<ImportKind, { name: string; problem: string }> = {
  'work-items': { name: 'ID', problem: 'The file has no ID column. Add it to the query and export again.' },
  'pull-requests': { name: 'Author', problem: 'The file has no Author column, so the pull requests cannot be linked to anyone.' }
};

const MONTHS_AND_MARKERS =
  /\b(jan(uary)?|feb(ruary)?|mar(ch)?|apr(il)?|may|june?|july?|aug(ust)?|sept?(ember)?|oct(ober)?|nov(ember)?|dec(ember)?|[ap]m)\b|(?<=\d)[tz]/gi;

export interface ImportColumn {
  name: string;
  use: string;
  isRequired: boolean;
}

/** The columns a file should have, for the help next to the import. */
export function columnsOf(kind: ImportKind): ImportColumn[] {
  return COLUMNS[kind].map(({ name, use }) => ({ name, use, isRequired: name === REQUIRED[kind].name }));
}

/** Somebody in the file who is not found on the roster. */
export interface UnknownPerson {
  key: string;
  label: string;
  /** The initials, or the roster name when somebody was chosen. */
  sentAs: string;
  memberId: string | null;
}

export interface MaskedImport {
  problem: string | null;
  /** With the header row. */
  rows: string[][];
  columnsLeftOut: string[];
  columnsMissing: ImportColumn[];
  sprintsLeftOut: string[];
  unknownPeople: UnknownPerson[];
}

export interface MaskingContext {
  kind: ImportKind;
  members: readonly TeamMember[];
  sprints: readonly Sprint[];
  /** Roster member by the name in the file, for people the roster knows under another name. */
  chosenMembers: Readonly<Record<string, string>>;
}

/** Roster members and sprints are sent by the name the server has already, other people by their initials, and titles become the reference. */
export function maskImport(text: string, { kind, members, sprints, chosenMembers }: MaskingContext): MaskedImport {
  const [header = [], ...rows] = readCsv(text);
  const names = header.map(simplify);
  const columns = COLUMNS[kind]
    .map(column => ({ ...column, index: findColumn(names, column.headers) }))
    .filter(column => column.index >= 0);

  const used = new Set(columns.map(column => column.index));
  const columnsLeftOut = header.filter((name, index) => name && !used.has(index));
  const columnsMissing = columnsOf(kind).filter(({ name }) => !columns.some(column => column.name === name));
  const required = REQUIRED[kind];
  if (!columns.some(column => column.name === required.name)) {
    return { problem: required.problem, rows: [], columnsLeftOut, columnsMissing, sprintsLeftOut: [], unknownPeople: [] };
  }

  const roster = byEveryName(members);
  const sprintNames = new Map(sprints.map(sprint => [sprint.name.trim().toLowerCase(), sprint.name]));
  const unknownPeople = findUnknownPeople(rows, columns.filter(column => column.content === 'person').map(column => column.index), roster, { members, chosenMembers });
  const sprintsLeftOut = new Set<string>();
  const firstWithTitle = new Map<string, string>();

  const maskPerson = (value: string): string => findOnRoster(value, roster)?.name ?? unknownPeople.get(labelOf(value).toLowerCase())!.sentAs;

  const maskSprint = (value: string): string => {
    const lastPart = value.split(/[\\/]/).at(-1)!.trim();
    const known = sprintNames.get(value.toLowerCase()) ?? sprintNames.get(lastPart.toLowerCase());
    if (!known) sprintsLeftOut.add(value);
    return known ?? '';
  };

  /** Work carried to the next sprint is recognised by its title, so equal titles stay equal. */
  const maskTitle = (value: string, row: string[]): string => {
    const cell = (name: string) => toReference(row[columns.find(column => column.name === name)?.index ?? -1] ?? '');
    if (kind === 'pull-requests') return `Pull request ${cell('PR Number')}`.trim();

    const title = `${cell('Parent')}|${value.toLowerCase().split(/\s+/).join(' ')}`;
    if (!firstWithTitle.has(title)) firstWithTitle.set(title, cell('ID'));
    return `Work item ${firstWithTitle.get(title)}`;
  };

  const maskCell = (content: Content, value: string, row: string[]): string => {
    if (!value) return '';
    switch (content) {
      case 'reference': return toReference(value);
      case 'title': return maskTitle(value, row);
      case 'person': return maskPerson(value);
      case 'sprint': return maskSprint(value);
      case 'number': return /^-?\d+([.,]\d+)?$/.test(value) ? value : '';
      case 'date': return /^\d[\d\s:./,+-]*$/.test(value.replace(MONTHS_AND_MARKERS, ' ').trim()) ? value : '';
      case 'label': return value;
    }
  };

  return {
    problem: null,
    rows: [columns.map(column => column.name), ...rows.map(row => columns.map(column => maskCell(column.content, row[column.index] ?? '', row)))],
    columnsLeftOut,
    columnsMissing,
    sprintsLeftOut: [...sprintsLeftOut],
    unknownPeople: [...unknownPeople.values()]
  };
}

/** "Microsoft.VSTS.Scheduling.StoryPoints" and "Story Points" are the same column. */
function simplify(header: string): string {
  return header.split('.').at(-1)!.toLowerCase().replace(/[^a-z0-9]/g, '');
}

function findColumn(names: string[], candidates: string[]): number {
  const match = candidates.find(candidate => names.includes(candidate));
  return match ? names.indexOf(match) : -1;
}

/** The number at the end, so "payroll/501" does not name the repository. */
function toReference(value: string): string {
  return /(\d+)\D*$/.exec(value)?.[1] ?? '';
}

function findUnknownPeople(
  rows: string[][],
  columns: number[],
  roster: Map<string, TeamMember>,
  { members, chosenMembers }: Pick<MaskingContext, 'members' | 'chosenMembers'>
): Map<string, UnknownPerson> {
  const labels = new Map<string, string>();
  for (const value of rows.flatMap(row => columns.map(index => row[index]))) {
    if (value && !findOnRoster(value, roster)) labels.set(labelOf(value).toLowerCase(), labels.get(labelOf(value).toLowerCase()) ?? labelOf(value));
  }

  const everybodysInitials = [...labels.values()].map(initialsOf);
  const seen = new Map<string, number>();
  const people = new Map<string, UnknownPerson>();

  for (const [key, label] of labels) {
    const initials = initialsOf(label);
    const isShared = everybodysInitials.filter(other => other === initials).length > 1;
    const count = (seen.get(initials) ?? 0) + 1;
    seen.set(initials, count);

    // A roster can hold initials too, but they do not say which of two people is meant.
    const member = members.find(({ id }) => id === chosenMembers[key])
      ?? (isShared ? undefined : members.find(({ name }) => isInitials(name) && name.replaceAll('.', '') === initials.replaceAll('.', '')));
    people.set(key, { key, label, sentAs: member?.name ?? (count > 1 ? `${initials}${count}` : initials), memberId: member?.id ?? null });
  }
  return people;
}

/** "Eve Stone", "Stone, Eve" and "eve.stone@example.com" are all E.S. */
function initialsOf(label: string): string {
  const name = label.split('@')[0].replace(/\([^)]*\)/g, ' ');
  const [last, first] = name.split(',');
  const words = (first ? `${first} ${last}` : name).split(/[\s._-]+/).filter(word => /^\p{L}/u.test(word));
  return words.map(word => `${[...word][0].toUpperCase()}.`).join('') || '?';
}

function isInitials(name: string): boolean {
  return /^(\p{Lu}\.?){2,}$/u.test(name);
}

function findOnRoster(value: string, roster: Map<string, TeamMember>): TeamMember | undefined {
  const [name, address] = splitIdentity(value);
  return [name, address, withoutDomain(address || name)].map(text => roster.get(text.toLowerCase())).find(member => member);
}

function labelOf(value: string): string {
  const [name, address] = splitIdentity(value);
  return name || address;
}

function splitIdentity(value: string): [name: string, address: string] {
  const address = /<([^>]*)>/.exec(value)?.[1].trim() ?? '';
  return [value.split('<')[0].trim(), address];
}

function withoutDomain(address: string): string {
  return address.split('@')[0].replaceAll('.', ' ').trim();
}

function byEveryName(members: readonly TeamMember[]): Map<string, TeamMember> {
  const roster = new Map<string, TeamMember>();
  for (const member of members) {
    const email = member.email ?? '';
    for (const name of [member.name, email, withoutDomain(email)]) {
      const key = name.trim().toLowerCase();
      if (key && !roster.has(key)) roster.set(key, member);
    }
  }
  return roster;
}
