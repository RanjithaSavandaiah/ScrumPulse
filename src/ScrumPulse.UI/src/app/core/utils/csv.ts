/** Reads quoted cells with commas, line breaks and doubled quotes, the same way the server does. */
export function readCsv(text: string): string[][] {
  const rows: string[][] = [];
  let row: string[] = [];
  let cell = '';
  let isQuoted = false;

  const endCell = () => {
    row.push(cell.trim());
    cell = '';
  };
  const endRow = () => {
    endCell();
    rows.push(row);
    row = [];
  };

  for (let position = 0; position < text.length; position++) {
    const character = text[position];

    if (isQuoted) {
      if (character !== '"') cell += character;
      else if (text[position + 1] === '"') cell += text[position++];
      else isQuoted = false;
    } else if (character === '"') isQuoted = true;
    else if (character === ',') endCell();
    else if (character === '\n') endRow();
    else if (character !== '\r') cell += character;
  }

  if (cell || row.length > 0) endRow();
  return rows.filter(cells => cells.some(value => value));
}

export function writeCsv(rows: readonly string[][]): string {
  return rows.map(row => row.map(cell => `"${cell.replaceAll('"', '""')}"`).join(',')).join('\n');
}
