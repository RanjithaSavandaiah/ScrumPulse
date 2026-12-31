import { Sprint, WorkItem } from '../../core/models/scrum.models';
import { pulseOf, tripsOf } from './sprint-pulse';

// Monday 2 March to Friday 13 March: ten working days.
const sprint = { id: 's1', startDate: '2026-03-02T00:00:00Z', endDate: '2026-03-13T00:00:00Z', committedStoryPoints: 20 } as Sprint;
const at = (day: number) => new Date(Date.UTC(2026, 2, day, 12));
const on = (day: number) => at(day).toISOString();
const done = (day: number, storyPoints: number, change: Partial<WorkItem> = {}) =>
  ({ sprintId: 's1', status: 'Done', storyPoints, completedAtUtc: on(day), ...change }) as WorkItem;

describe('Sprint pulse', () => {
  it('has a beat for each working day', () => {
    const { days, daysLeft } = pulseOf(sprint, [], at(4));

    expect(days.map(({ date }) => date.slice(-2))).toEqual(['02', '03', '04', '05', '06', '09', '10', '11', '12', '13']);
    expect(days.filter(({ isToday }) => isToday).map(({ date }) => date)).toEqual(['2026-03-04']);
    expect(days.filter(({ isFuture }) => isFuture).length).toBe(7);
    expect(daysLeft).toBe(7);
  });

  it('has no beat on a holiday of the whole squad, and does not plan with it', () => {
    const daysOff = new Set(['2026-03-04', '2026-03-16']);
    const { days, daysLeft } = pulseOf(sprint, [], at(3), daysOff);
    expect([days.length, days.some(({ date }) => date === '2026-03-04'), daysLeft]).toEqual([9, false, 7]);

    // On a holiday nothing is expected, so the sprint is not silent.
    expect(pulseOf(sprint, [done(4, 2)], at(5), daysOff).days.find(({ points }) => points > 0)?.date).toBe('2026-03-03');
  });

  it('counts every step forward and the points that were finished', () => {
    const items = [
      done(3, 5, { pickedUpAtUtc: on(2), prCreatedAtUtc: on(3), prApprovedAtUtc: on(3) }),
      done(4, 3), done(4, 8, { sprintId: 's2' }),
      { sprintId: 's1', status: 'InProgress', storyPoints: 2, pickedUpAtUtc: on(4), completedAtUtc: on(4) } as WorkItem
    ];
    const pulse = pulseOf(sprint, items, at(5));

    expect(pulse.days.slice(0, 3).map(({ moves, points }) => [moves, points])).toEqual([[1, 0], [3, 5], [3, 3]]);
    expect([pulse.delivered, pulse.planned]).toEqual([8, 20]);
  });

  it('gives weekend work to the Friday before', () => {
    const { days } = pulseOf(sprint, [done(7, 2), done(15, 1), done(20, 1)], at(16));

    expect(days.filter(({ moves }) => moves > 0).map(({ date, points }) => [date, points])).toEqual([['2026-03-06', 2], ['2026-03-13', 1]]);
  });

  it('is flat on a silent day and higher the more moved', () => {
    const { line, silentDays } = pulseOf(sprint, [done(3, 1), done(4, 1), done(4, 1)], at(5));
    const tops = [...line.matchAll(/L([\d.]+) ([\d.]+)/g)].map(([, x, y]) => [Number(x), Number(y)]);
    const height = (x: number) => tops.find(([position]) => position === x)![1];

    expect([height(50), height(350)]).toEqual([104, 104]);
    expect(height(250)).toBeLessThan(height(150));
    expect(height(150)).toBeLessThan(104);
    expect(silentDays).toBe(1);
  });

  it('forecasts from the third day', () => {
    const forecast = (points: number, day = 6) => pulseOf(sprint, [done(3, points)], at(day)).forecast;

    expect(forecast(10)).toEqual({ points: 20, state: 'On track' });
    expect(forecast(8)).toEqual({ points: 16, state: 'At risk' });
    expect(forecast(2)).toEqual({ points: 4, state: 'Behind' });
    expect(forecast(10, 3)).toBeNull();
  });

  it('plans with the points of the items when nothing was committed', () => {
    const open = { ...sprint, committedStoryPoints: 0 };

    expect(pulseOf(open, [done(3, 4), { sprintId: 's1', status: 'Backlog', storyPoints: 6 } as WorkItem], at(6)).planned).toBe(10);
    expect(pulseOf(open, [], at(6)).forecast).toBeNull();
  });

  it('has not started before the first day', () => {
    const pulse = pulseOf(sprint, [], new Date(Date.UTC(2026, 1, 27)));

    expect([pulse.line, pulse.daysLeft]).toEqual(['M0 104 ', 10]);
  });

  describe('arrival', () => {
    const trips = (items: WorkItem[], day = 6) => tripsOf(pulseOf(sprint, items, at(day)));

    it('depends on how fast the squad goes', () => {
      // Ten points in five days, eight of them in one day.
      expect(trips([done(3, 8), done(5, 2)])).toEqual([
        { by: 'walk', date: '2026-03-20', daysLate: 5, pointsInTime: 15 },
        { by: 'car', date: '2026-03-13', daysLate: 0, pointsInTime: 20 },
        { by: 'flight', date: '2026-03-10', daysLate: -3, pointsInTime: 20 }
      ]);
    });

    it('is today when everything is done', () => {
      expect(trips([done(3, 21)]).map(({ date, daysLate }) => [date, daysLate])).toEqual(Array(3).fill(['2026-03-06', -5]));
    });

    it('is not in sight when nothing is finished', () => {
      expect(trips([]).map(({ date, pointsInTime }) => [date, pointsInTime])).toEqual(Array(3).fill([null, 0]));
    });
  });
});
