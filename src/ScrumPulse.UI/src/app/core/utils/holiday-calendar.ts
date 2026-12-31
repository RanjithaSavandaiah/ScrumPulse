import { PublicHoliday, TeamLeave, TeamMember } from '../models/scrum.models';
import { countWorkingDays } from './date-utils';

/** Dates such as 2027-01-26. */
export type DaysOff = ReadonlySet<string>;

const sameLocation = (left: string, right: string) => left.trim().toLowerCase() === right.trim().toLowerCase();

/** Holidays of somebody who works there. */
export function daysOffAt(holidays: readonly PublicHoliday[], location: string | undefined): DaysOff {
  return new Set(holidays.filter(holiday => !holiday.location || sameLocation(holiday.location, location ?? '')).map(({ date }) => date));
}

/** Days on which nobody of these people works. */
export function daysOffForAll(holidays: readonly PublicHoliday[], people: readonly TeamMember[]): DaysOff {
  const each = people.map(person => daysOffAt(holidays, person.location));
  const everybody = daysOffAt(holidays.filter(holiday => !holiday.location), '');
  return each.length === 0 ? everybody : new Set([...each[0]].filter(date => each.every(daysOff => daysOff.has(date))));
}

/** Days of the leave that would have been working days, between two dates. */
export function leaveDaysWithin(leave: TeamLeave, start: string, end: string, daysOff: DaysOff): number {
  const from = [leave.startDate, start].map(date => date.slice(0, 10)).sort()[1];
  const to = [leave.endDate, end].map(date => date.slice(0, 10)).sort()[0];
  const days = countWorkingDays(from, to, daysOff);
  return leave.leaveSlot && leave.leaveSlot !== 'FullDay' ? Math.min(0.5, days) : days;
}

export interface SquadTime {
  /** Days on which at least one of them works. */
  workingDays: number;
  /** Working days of all of them together, before leave. */
  personDays: number;
  leaveDays: number;
  leaves: { leave: TeamLeave; person: TeamMember; days: number }[];
}

/** How much time these people have between two dates. Only approved leave counts. */
export function squadTimeOf(people: readonly TeamMember[], leaves: readonly TeamLeave[], holidays: readonly PublicHoliday[], start: string, end: string): SquadTime {
  const away = people.flatMap(person => {
    const daysOff = daysOffAt(holidays, person.location);
    return leaves
      .filter(leave => leave.isApproved && leave.teamMemberId === person.id)
      .map(leave => ({ leave, person, days: leaveDaysWithin(leave, start, end, daysOff) }))
      .filter(({ days }) => days > 0);
  });

  return {
    workingDays: countWorkingDays(start, end, daysOffForAll(holidays, people)),
    personDays: people.reduce((sum, person) => sum + countWorkingDays(start, end, daysOffAt(holidays, person.location)), 0),
    leaveDays: away.reduce((sum, { days }) => sum + days, 0),
    leaves: away
  };
}

/** The places these people work at, each one once. */
export function locationsOf(people: readonly TeamMember[]): string[] {
  const names = people.map(({ location }) => location?.trim()).filter(location => location);
  return names.filter((name, index) => names.findIndex(other => sameLocation(other, name)) === index).sort((left, right) => left.localeCompare(right));
}
