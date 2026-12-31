import { ANNA, ids } from '../../testing/squad-data.spec';
import { SquadHarness } from '../../testing/squad-harness.spec';
import { AddHolidaysModalComponent } from './components/add-holidays-modal/add-holidays-modal.component';
import { BookLeaveModalComponent } from './components/book-leave-modal/book-leave-modal.component';
import { PublicHolidaysComponent } from './components/public-holidays/public-holidays.component';

const holiday = (id: string, date: string, location = '') => ({ id, date, name: 'Day ' + id, location });
let squad: SquadHarness;

describe('Public holidays', () => {
  beforeEach(() => (squad = new SquadHarness()));
  afterEach(() => localStorage.clear());

  it('shows what comes and what has been, and lets only a Scrum Master change it', () => {
    const { fixture, component } = squad.render(PublicHolidaysComponent);
    const page = fixture.nativeElement as HTMLElement;
    expect(page.textContent).toContain('Your Scrum Master can add them');

    squad.load({ members: [{ ...ANNA, location: 'Pune' }], holidays: [holiday('1', '2020-01-01'), holiday('2', '2020-02-01'), holiday('3', '2999-01-01', 'pune'), holiday('4', '2999-02-01', 'Oslo')] });
    fixture.detectChanges();
    expect([ids(component.upcoming()), ids(component.past())]).toEqual([['3', '4'], ['2', '1']]);
    expect(page.querySelectorAll('.warning').length).toBe(1);
    expect(page.querySelector('button')).toBeNull();

    squad.asScrumMaster();
    fixture.detectChanges();
    expect(page.querySelectorAll('.remove').length).toBe(4);
  });

  it('adds and removes holidays', () => {
    squad.asScrumMaster().load({ holidays: [holiday('1', '2999-01-01')] });
    const { component } = squad.render(PublicHolidaysComponent);
    const add = spyOn(squad.state, 'addHolidays');
    const remove = spyOn(squad.state, 'deleteHoliday');
    const request = { location: '', days: [{ date: '2027-01-26', name: 'A' }] };

    component.isAdding.set(true);
    component.onSave(request);
    expect(add).toHaveBeenCalledOnceWith(request);
    expect(component.isAdding()).toBeFalse();
    component.onConfirmDelete(component.upcoming()[0]);
    expect(remove).toHaveBeenCalledOnceWith('1');
    expect(component.holidayToDelete()).toBeNull();
  });

  it('saves a pasted list only when every line is clear', () => {
    const { component } = squad.render(AddHolidaysModalComponent, { locations: ['Pune'] });
    const saved = jasmine.createSpy();
    component.save.subscribe(saved);
    const enter = (list: string) => { component.entry.set({ location: 'Pune', list }); component.onSave(); return component.problem(); };

    expect(enter('')).toBe('');
    expect(enter('nonsense')).toContain('the marked line');
    expect(enter('nonsense\nmore')).toContain('2 marked lines');
    expect(enter(Array.from({ length: 101 }, () => '2027-01-26 A').join('\n'))).toContain('at most 100');
    expect(saved).not.toHaveBeenCalled();
    expect(enter('2027-01-26 A\n2027-01-26 B')).toBe('');
    expect(saved).toHaveBeenCalledOnceWith({ location: 'Pune', days: [{ date: '2027-01-26', name: 'B' }] });
  });

  it('does not take leave for a holiday', () => {
    squad.load({ members: [{ ...ANNA, location: 'Pune' }], holidays: [holiday('1', '2026-03-03', 'Pune'), holiday('2', '2026-03-04', 'Oslo'), holiday('3', '2026-03-07')] });
    const { component } = squad.render(BookLeaveModalComponent);
    component.fields.startDate().value.set('2026-03-02');
    component.fields.endDate().value.set('2026-03-09');
    expect([component.selectedDurationDays, ids(component.holidaysInside)]).toEqual([5, ['1']]);
    component.applyDuration(3);
    expect(component.leave().endDate).toBe('2026-03-05');
    component.fields.startDate().value.set('2026-03-03');
    component.applyHalfDay('FirstHalf');
    expect(component.selectedDurationDays).toBe(0);
  });
});
