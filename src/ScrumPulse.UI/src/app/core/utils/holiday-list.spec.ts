import { readHolidayList } from './holiday-list';

const read = (line: string) => {
  const [{ date, name, problem }] = readHolidayList(line);
  return problem || `${date} ${name}`;
};

describe('readHolidayList', () => {
  for (const line of [
    '2027-01-26 Republic Day', '26 Jan 2027 Republic Day', '26th January 2027 - Republic Day', '26-Jan-2027, Republic Day', 'January 26, 2027: Republic Day',
    '26.01.2027 Republic Day', '26/01/2027\tRepublic Day', '1/26/2027 "Republic Day"', 'Tuesday, 26 January 2027 | Republic Day', 'Tue 26 Jan 2027 – Republic Day'
  ]) {
    it(`understands ${JSON.stringify(line)}`, () => expect(read(line)).toBe('2027-01-26 Republic Day'));
  }

  it('asks instead of guessing', () => {
    expect(read('05/01/2027 New day')).toContain('month as a word');
    expect(read('05.01.2027 New day')).toBe('2027-01-05 New day');
    expect(read('05/05/2027 New day')).toBe('2027-05-05 New day');
  });

  it('says what is wrong with a line', () => {
    expect(read('Republic Day')).toContain('Start with the date');
    expect(read('31 Feb 2027 Never')).toContain('does not exist');
    expect(read('31 Foo 2027 Never')).toContain('does not exist');
    expect(read('26 Jan 2027')).toContain('name of the holiday is missing');
    expect(read('26 Jan 2027 ' + 'x'.repeat(101))).toContain('longer than 100');
  });

  it('skips empty lines', () => expect(readHolidayList('\n 2027-01-26 A \r\n\n2027-01-27 B').map(({ name }) => name)).toEqual(['A', 'B']));
});
