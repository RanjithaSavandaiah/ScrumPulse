export const ANNA = { id: 'm1', name: 'Anna (Dev)', role: 'Developer', teamId: 'A' };
export const BOB = { id: 'm2', name: 'Bob', role: 'QaEngineer', teamId: 'A' };
export const EVE = { id: 'm9', name: 'Eve', role: 'Developer', teamId: 'B' };
export const SPRINT = { id: 's1', name: 'One', isActive: true, startDate: '2026-03-02', endDate: '2026-03-13', dailyWorkingHours: 8, committedStoryPoints: 10 };
export const OLD_SPRINT = { id: 's2', name: 'Two', isActive: false, startDate: '2026-02-02', endDate: '2026-02-13' };

export const ids = (list: readonly { id: string }[]) => list.map(item => item.id);
export const select = (value: string) => ({ target: { value } }) as unknown as Event;
export const click = { stopPropagation: () => undefined } as unknown as MouseEvent;
