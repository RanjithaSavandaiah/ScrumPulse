import { Sprint, WorkItem } from '../../core/models/scrum.models';
import { DAY_IN_MS } from '../../core/utils/date-utils';
import { DaysOff } from '../../core/utils/holiday-calendar';

export const PULSE_HEIGHT = 130;
const BASELINE = 104;
const HIGHEST_BEAT = 84;
const BEAT_WIDTH = 12;
const MIN_DAYS_FOR_A_FORECAST = 3;

export interface PulseDay {
  /** Without a time, such as 2026-03-04. */
  date: string;
  /** From 0 to 1000. */
  x: number;
  moves: number;
  points: number;
  isToday: boolean;
  isFuture: boolean;
}

export interface Forecast {
  points: number;
  state: 'On track' | 'At risk' | 'Behind';
}

export interface SprintPulse {
  days: PulseDay[];
  line: string;
  delivered: number;
  planned: number;
  silentDays: number;
  daysLeft: number;
  /** Null in the first days, or when nothing was planned. */
  forecast: Forecast | null;
  daysOff: DaysOff;
}

/** How much moved on each working day of the sprint, and where that leads. */
export function pulseOf(sprint: Sprint, allItems: WorkItem[], now = new Date(), daysOff: DaysOff = new Set()): SprintPulse {
  const items = allItems.filter(item => item.sprintId === sprint.id);
  const today = now.toISOString().slice(0, 10);
  const dates = workingDays(sprint.startDate, sprint.endDate, daysOff);

  const movedOn = items.flatMap(item => [item.pickedUpAtUtc, item.prCreatedAtUtc, item.prApprovedAtUtc, item.prMergedAtUtc, item.qaStartedAtUtc, item.completedAtUtc])
    .filter(date => date !== undefined && date !== null)
    .map(date => workingDayOf(dates, date));
  const done = items.filter(item => item.status === 'Done');

  const days = dates.map((date, index): PulseDay => ({
    date,
    x: ((index + 0.5) * 1000) / dates.length,
    moves: movedOn.filter(moved => moved === date).length,
    points: done.filter(item => item.completedAtUtc && workingDayOf(dates, item.completedAtUtc) === date).reduce((sum, item) => sum + item.storyPoints, 0),
    isToday: date === today,
    isFuture: date > today
  }));

  const past = days.filter(day => !day.isFuture);
  const delivered = done.reduce((sum, item) => sum + item.storyPoints, 0);
  const planned = sprint.committedStoryPoints || items.reduce((sum, item) => sum + item.storyPoints, 0);

  return {
    days,
    line: lineThrough(past),
    delivered,
    planned,
    silentDays: past.filter(day => day.moves === 0 && !day.isToday).length,
    daysLeft: days.length - past.length,
    forecast: planned > 0 && past.length >= MIN_DAYS_FOR_A_FORECAST ? forecastOf(delivered, planned, past.length, days.length) : null,
    daysOff
  };
}

function forecastOf(delivered: number, planned: number, daysPassed: number, daysInSprint: number): Forecast {
  const points = Math.round((delivered / daysPassed) * daysInSprint);
  return { points, state: points >= planned * 0.95 ? 'On track' : points >= planned * 0.75 ? 'At risk' : 'Behind' };
}

export type Travel = 'walk' | 'car' | 'flight';

export interface Trip {
  by: Travel;
  /** When everything planned is done. Null when that is not in sight. */
  date: string | null;
  /** Working days after the end of the sprint. Negative when it is early. */
  daysLate: number;
  pointsInTime: number;
}

const FARTHEST = 130;

/** When the squad arrives at half its pace, at the pace so far, and if every day were like its best one. */
export function tripsOf({ days, planned, delivered, daysLeft, daysOff }: SprintPulse): Trip[] {
  const past = days.filter(day => !day.isFuture);
  const pace = delivered / past.length;
  const paces: [Travel, number][] = [['walk', pace / 2], ['car', pace], ['flight', Math.max(pace, ...past.map(({ points }) => points))]];

  return paces.map(([by, points]) => {
    const needed = delivered >= planned ? 0 : Math.ceil((planned - delivered) / points);
    return {
      by,
      date: needed <= FARTHEST ? addWorkingDays(past[past.length - 1].date, needed, daysOff) : null,
      daysLate: needed - daysLeft,
      pointsInTime: Math.min(planned, Math.round(delivered + points * daysLeft))
    };
  });
}

function addWorkingDays(date: string, count: number, daysOff: DaysOff): string {
  const day = new Date(date);
  for (let left = count; left > 0;) {
    day.setUTCDate(day.getUTCDate() + 1);
    if (day.getUTCDay() % 6 !== 0 && !daysOff.has(day.toISOString().slice(0, 10))) left--;
  }
  return day.toISOString().slice(0, 10);
}

function workingDays(start: string, end: string, daysOff: DaysOff): string[] {
  const days: string[] = [];
  const last = Date.parse(end.slice(0, 10));

  for (let day = Date.parse(start.slice(0, 10)); day <= last; day += DAY_IN_MS) {
    const date = new Date(day);
    const text = date.toISOString().slice(0, 10);
    if (date.getUTCDay() % 6 !== 0 && !daysOff.has(text)) days.push(text);
  }

  return days;
}

/** Work at the weekend or on a holiday belongs to the working day before. */
function workingDayOf(days: string[], date: string): string | undefined {
  const moved = date.slice(0, 10);
  const last = days[days.length - 1];
  return moved > last && Date.parse(moved) - Date.parse(last) > 2 * DAY_IN_MS ? undefined : days.filter(day => day <= moved).at(-1);
}

/** Flat on a silent day, and otherwise a beat as high as the work that moved. */
function lineThrough(days: PulseDay[]): string {
  const most = Math.max(1, ...days.map(day => day.moves));

  const beats = days.map(({ x, moves }) => {
    if (moves === 0) return `L${x} ${BASELINE}`;
    const height = 14 + (moves / most) * (HIGHEST_BEAT - 14);
    return `L${x - BEAT_WIDTH} ${BASELINE} L${x - BEAT_WIDTH / 2} ${BASELINE + 7} L${x} ${BASELINE - height} L${x + BEAT_WIDTH / 2} ${BASELINE + 14} L${x + BEAT_WIDTH} ${BASELINE}`;
  });

  return `M0 ${BASELINE} ${beats.join(' ')}`;
}
