const MONTHS = ['jan', 'feb', 'mar', 'apr', 'may', 'jun', 'jul', 'aug', 'sep', 'oct', 'nov', 'dec'];
const NAME_LENGTH = 100;

export interface HolidayLine {
  text: string;
  /** Such as 2027-01-26. Empty when there is a problem. */
  date: string;
  name: string;
  problem: string;
}

/** Reads a list as people copy it from a mail, a web page or Excel: one day on each line, first the date and then the name. */
export function readHolidayList(list: string): HolidayLine[] {
  return list.split(/\r?\n/).map(line => line.trim()).filter(line => line).map(readLine);
}

function readLine(text: string): HolidayLine {
  const withoutWeekday = text.replace(/^(mon|tue|wed|thu|fri|sat|sun)[a-z]*[.,]?\s+/i, '');
  const failed = (problem: string): HolidayLine => ({ text, date: '', name: '', problem });

  const found = findDate(withoutWeekday);
  if (!found) return failed('Start with the date, such as 26 Jan 2027');
  if (found.isAmbiguous) return failed('Write the month as a word. This can be two different days');

  const date = toRealDate(found.year, found.month, found.day);
  if (!date) return failed('This day does not exist');

  const name = withoutWeekday.slice(found.length).replace(/^[\s,;:|–-]+/, '').replace(/^"|"$/g, '').trim();
  if (!name) return failed('The name of the holiday is missing');
  return name.length > NAME_LENGTH ? failed(`The name is longer than ${NAME_LENGTH} characters`) : { text, date, name, problem: '' };
}

interface FoundDate {
  year: number;
  month: number;
  day: number;
  length: number;
  isAmbiguous?: boolean;
}

function findDate(text: string): FoundDate | null {
  const iso = /^(\d{4})-(\d{1,2})-(\d{1,2})(?!\d)/.exec(text);
  if (iso) return { year: +iso[1], month: +iso[2], day: +iso[3], length: iso[0].length };

  const dayFirst = /^(\d{1,2})(?:st|nd|rd|th)?[\s.-]+([a-z]{3,})[\s.,-]+(\d{4})/i.exec(text);
  if (dayFirst) return { year: +dayFirst[3], month: monthOf(dayFirst[2]), day: +dayFirst[1], length: dayFirst[0].length };

  const monthFirst = /^([a-z]{3,})\.?\s+(\d{1,2})(?:st|nd|rd|th)?,?\s+(\d{4})/i.exec(text);
  if (monthFirst) return { year: +monthFirst[3], month: monthOf(monthFirst[1]), day: +monthFirst[2], length: monthFirst[0].length };

  const numbers = /^(\d{1,2})([./-])(\d{1,2})\2(\d{4})/.exec(text);
  if (!numbers) return null;

  const [first, second] = [+numbers[1], +numbers[3]];
  const isMonthFirst = numbers[2] !== '.' && second > 12;
  return {
    year: +numbers[4],
    month: isMonthFirst ? first : second,
    day: isMonthFirst ? second : first,
    length: numbers[0].length,
    // Only a full stop is always day and month. The rest depends on the country.
    isAmbiguous: numbers[2] !== '.' && first <= 12 && second <= 12 && first !== second
  };
}

const monthOf = (word: string) => MONTHS.indexOf(word.slice(0, 3).toLowerCase()) + 1;

function toRealDate(year: number, month: number, day: number): string {
  const date = new Date(Date.UTC(year, month - 1, day));
  return date.getUTCMonth() === month - 1 && date.getUTCDate() === day ? date.toISOString().slice(0, 10) : '';
}
