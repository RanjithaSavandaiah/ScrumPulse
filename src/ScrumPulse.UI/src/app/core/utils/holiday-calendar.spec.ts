import { ANNA, BOB } from '../../testing/squad-data.spec';
import { TeamLeave, TeamMember } from '../models/scrum.models';
import { daysOffAt, daysOffForAll, leaveDaysWithin, locationsOf, squadTimeOf } from './holiday-calendar';

const holiday = (date: string, location = '') => ({ id: date + location, date, name: 'Holiday', location });
const at = (person: object, location: string) => ({ ...person, location }) as TeamMember;
const leave = (teamMemberId: string, startDate: string, endDate: string, more: object = {}) => ({ teamMemberId, startDate, endDate, isApproved: true, leaveSlot: 'FullDay', ...more }) as TeamLeave;

describe('holiday calendar', () => {
  // 2 March 2026 is a Monday.
  const holidays = [holiday('2026-03-02'), holiday('2026-03-03', 'Pune'), holiday('2026-03-04', 'Oslo')];

  it('gives people the holidays of their location, and those for everybody', () => {
    expect([...daysOffAt(holidays, ' pune ')]).toEqual(['2026-03-02', '2026-03-03']);
    expect([...daysOffAt(holidays, undefined)]).toEqual(['2026-03-02']);
  });

  it('stops the whole squad only when nobody works', () => {
    expect([...daysOffForAll(holidays, [at(ANNA, 'Pune'), at(BOB, 'Oslo')])]).toEqual(['2026-03-02']);
    expect([...daysOffForAll(holidays, [at(ANNA, 'Pune')])]).toEqual(['2026-03-02', '2026-03-03']);
    expect([...daysOffForAll(holidays, [])]).toEqual(['2026-03-02']);
  });

  it('counts only the part of a leave that is inside, without weekends and holidays', () => {
    const inside = (start: string, end: string, more = {}) => leaveDaysWithin(leave('m1', start, end, more), '2026-03-02', '2026-03-13T00:00:00Z', daysOffAt(holidays, 'Pune'));
    expect(inside('2026-02-23', '2026-03-04')).toBe(1);
    expect(inside('2026-03-12', '2026-03-20')).toBe(2);
    expect(inside('2026-03-07', '2026-03-08')).toBe(0);
    expect(inside('2026-05-01', '2026-05-02')).toBe(0);
    expect(inside('2026-03-05', '2026-03-05', { leaveSlot: 'FirstHalf' })).toBe(0.5);
    expect(inside('2026-03-03', '2026-03-03', { leaveSlot: 'FirstHalf' })).toBe(0);
  });

  it('adds up the time of people with different holidays', () => {
    const leaves = [leave('m1', '2026-03-03', '2026-03-05'), leave('m2', '2026-03-05', '2026-03-05', { isApproved: false }), leave('m9', '2026-03-05', '2026-03-05')];
    const time = squadTimeOf([at(ANNA, 'Pune'), at(BOB, 'Oslo')], leaves, holidays, '2026-03-02', '2026-03-06');
    expect([time.workingDays, time.personDays, time.leaveDays]).toEqual([4, 6, 2]);
    expect(time.leaves.map(({ person, days }) => [person.id, days])).toEqual([['m1', 2]]);
  });

  it('lists each location once', () => {
    expect(locationsOf([at(ANNA, 'Pune'), at(BOB, ' Oslo '), at(BOB, 'pune'), at(BOB, ''), BOB as never])).toEqual(['Oslo', 'Pune']);
  });
});
