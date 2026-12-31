import { fakeAsync, tick } from '@angular/core/testing';
import { calculateWorkingDays, calculateWorkingHours, generateCalendarYearMonths, generateDynamicMonths, getCalendarYearRange, getSprintDateRange, isLeaveInPeriod, toDateOnlyString } from './date-utils';
import { getBadgeLabel, getInitials, getRoleLabel, isDeliveryRole, isLeadershipRole } from './format-utils';
import { TypewriterQueue } from './typewriter-queue';

describe('Formatting and dates', () => {
  it('labels badges and roles', () => {
    const badges = ['Problem Solver', 'Team Player', 'Goal Crusher', 'Quality Guardian', 'Innovation Star', 'Client Shoutout'];
    const names = ['ProblemSolver', 'TeamPlayer', 'GoalCrusher', 'QualityGuardian', 'InnovationStar', 'ClientShoutout'];
    expect(names.map(getBadgeLabel)).toEqual(badges);
    expect([null, 'Other'].map(getBadgeLabel)).toEqual(['Kudos', 'Other']);

    const roles = ['Scrum Master', 'Developer', 'QA Engineer', 'CDL', 'Product Owner', 'Agile Coach'];
    expect(['ScrumMaster', 'Developer', 'QaEngineer', 'Cdl', 'ProductOwner', 'AgileCoach', 'ClientStakeholder', 'Guest', undefined].map(getRoleLabel)).toEqual([...roles, 'Product Owner', 'Guest', '']);
    expect([getInitials(null), getInitials('(QA)'), getInitials('Anna Maria Berg'), getInitials('bob')]).toEqual(['??', '??', 'AB', 'BO']);
    expect([isDeliveryRole(null), isDeliveryRole('QaEngineer'), isLeadershipRole(null), isLeadershipRole('Cdl'), isLeadershipRole('ProductOwner'), isLeadershipRole('Developer')]).toEqual([false, true, false, true, true, false]);
  });

  it('decides whether leave falls in a period', () => {
    const leave = { startDate: '2026-03-10', endDate: '2026-03-12' };
    const inside = (period: string, start?: string, end?: string) => isLeaveInPeriod(leave, period, start, end);

    expect([inside(''), inside('ALL'), inside('YEAR_2026'), inside('YEAR_2025'), inside('YEAR_x'), inside('2026-03'), inside('2026-04'), inside('other')]).toEqual([true, true, true, false, true, true, false, true]);
    expect([inside('CUSTOM'), inside('CUSTOM', '2026-03-12'), inside('CUSTOM', '2026-03-13'), inside('CUSTOM', '', '2026-03-10'), inside('CUSTOM', '', '2026-03-09'), inside('CUSTOM', '2026-03-01', '2026-03-31'), inside('CUSTOM', 'bad', 'bad')]).toEqual([true, true, false, true, false, true, true]);
    expect([isLeaveInPeriod({}, '2026-03'), isLeaveInPeriod({ startDate: 'bad' }, '2026-03'), isLeaveInPeriod({ startDate: '2026-03-10' }, '2026-03')]).toEqual([false, false, true]);
    expect([toDateOnlyString(null), toDateOnlyString(new Date(2026, 2, 5)), toDateOnlyString('March 5, 2026')]).toEqual([null, '2026-03-05', '2026-03-05']);
  });

  it('counts working days and hours', () => {
    expect([calculateWorkingDays(null, null), calculateWorkingDays('2026-03-06', '2026-03-09'), calculateWorkingDays('2026-03-07', '2026-03-08'), calculateWorkingDays('2026-03-09', '2026-03-06')]).toEqual([10, 2, 1, 0]);

    const hours = (start: string, end: string) => calculateWorkingHours(start, end);
    expect(hours('2026-03-02T10:00:00', '2026-03-02T12:30:00')).toBe(2.5);
    expect(hours('2026-03-02T18:00:00', '2026-03-02T19:00:00')).toBe(0);
    expect(hours('2026-03-07T10:00:00', '2026-03-07T12:00:00')).toBe(0);
    expect(hours('2026-03-06T16:30:00', '2026-03-09T10:00:00')).toBe(2);
    expect(hours('2026-03-02T19:00:00', '2026-03-05T08:00:00')).toBe(17);
    expect(hours('2026-03-07T10:00:00', '2026-03-08T10:00:00')).toBe(0);
    expect([calculateWorkingHours(null, null), hours('bad', 'bad'), hours('2026-03-03', '2026-03-02')]).toEqual([0, 0, 0]);
  });

  it('builds period choices', () => {
    const year = new Date().getFullYear();
    expect(generateDynamicMonths(1, 1, true).map(option => option.value)[0]).toBe('ALL');
    expect(generateCalendarYearMonths(year).filter(option => option.label.includes('Current')).length).toBe(1);
    expect(getCalendarYearRange(2026)).toEqual({ startDate: '2026-01-01', endDate: '2026-12-31' });
    expect([getSprintDateRange(null, null), getSprintDateRange('2026-03-02', '2026-03-13')]).toEqual([null, { startDate: '2026-03-02', endDate: '2026-03-13' }]);
  });
});

describe('Typing out text', () => {
  it('releases text gradually, and all of it on request', fakeAsync(() => {
    const typed: string[] = [];
    const queue = new TypewriterQueue(text => typed.push(text), { tickMs: 10, maximumDrainMs: 30 });
    queue.enqueue('');
    expect(queue.isRevealing).toBeFalse();
    queue.enqueue('hello ');
    queue.enqueue('world');
    expect(queue.pendingLength).toBe(11);
    tick(10);
    expect(typed.join('').length).toBeLessThan(11);
    tick(100);
    expect([typed.join(''), queue.isRevealing]).toEqual(['hello world', false]);
    queue.flush();
    queue.enqueue('rest');
    queue.flush();
    expect(typed.at(-1)).toBe('rest');
    queue.enqueue('dropped');
    queue.dispose();
    tick(100);
    expect(typed.at(-1)).toBe('rest');
  }));
});
