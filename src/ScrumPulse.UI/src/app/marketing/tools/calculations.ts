export interface ParsedNumbers {
  values: number[];
  rejected: string[];
}

/** Accepts numbers separated by anything, for example a column from Excel. */
export function parseNumbers(text: string): ParsedNumbers {
  const parts = text.split(/[\s,;]+/).filter(Boolean);
  const isNumber = (part: string) => /^\d+(\.\d+)?$/.test(part);
  return { values: parts.filter(isNumber).map(Number), rejected: parts.filter(part => !isNumber(part)) };
}

export function percentile(values: readonly number[], share: number): number {
  const sorted = [...values].sort((left, right) => left - right);
  return sorted[Math.max(0, Math.ceil(share * sorted.length) - 1)];
}

/** Always the same numbers for the same input. */
function randomSource(seed: number): () => number {
  return () => {
    seed = (seed + 0x6d2b79f5) | 0;
    let mixed = Math.imul(seed ^ (seed >>> 15), 1 | seed);
    mixed = (mixed + Math.imul(mixed ^ (mixed >>> 7), 61 | mixed)) ^ mixed;
    return ((mixed ^ (mixed >>> 14)) >>> 0) / 4294967296;
  };
}

export interface ForecastRow {
  sprints: number;
  /** Percent of the runs that were done within this many Sprints. */
  chance: number;
}

export interface Forecast {
  rows: ForecastRow[];
  even: number;
  likely: number;
  safe: number;
}

const SIMULATED_FUTURES = 200_000;

/** Monte Carlo: draws past Sprints at random until the work is done. */
export function forecastSprints(history: readonly number[], items: number): Forecast | null {
  if (items <= 0 || !history.some(finished => finished > 0)) return null;

  const random = randomSource(7);
  const results: number[] = [];
  for (let future = 0; future < SIMULATED_FUTURES; future++) {
    let left = items;
    let sprints = 0;
    while (left > 0) {
      left -= history[Math.floor(random() * history.length)];
      sprints++;
    }
    results.push(sprints);
  }

  const first = percentile(results, 0.01);
  const last = percentile(results, 0.99);
  const rows = Array.from({ length: last - first + 1 }, (_, index) => {
    const sprints = first + index;
    const share = results.filter(result => result <= sprints).length / results.length;
    // A forecast is never 100% certain.
    return { sprints, chance: Math.min(99, Math.round(share * 100)) };
  });
  return { rows, even: percentile(results, 0.5), likely: percentile(results, 0.85), safe: percentile(results, 0.95) };
}

export interface CapacityInput {
  people: number;
  days: number;
  hoursPerDay: number;
  publicHolidays: number;
  leaveDays: number;
  meetingShare: number;
  supportShare: number;
}

export interface CapacityStep {
  label: string;
  hours: number;
}

export function sprintCapacity(input: CapacityInput): CapacityStep[] {
  const onPaper = input.people * input.days * input.hoursPerDay;
  const afterHolidays = onPaper - input.people * input.publicHolidays * input.hoursPerDay;
  const afterLeave = Math.max(0, afterHolidays - input.leaveDays * input.hoursPerDay);
  const afterMeetings = afterLeave * (1 - input.meetingShare / 100);
  const afterSupport = afterMeetings * (1 - input.supportShare / 100);

  return [
    { label: 'On paper', hours: onPaper },
    { label: 'After public holidays', hours: Math.max(0, afterHolidays) },
    { label: 'After leave', hours: afterLeave },
    { label: 'After Scrum events and other meetings', hours: afterMeetings },
    { label: 'After reviews, questions and support', hours: afterSupport }
  ].map(step => ({ ...step, hours: Math.round(step.hours) }));
}
