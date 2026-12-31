import { createReducer, on } from '@ngrx/store';
import { PublicHoliday, SprintCapacity, TeamLeave } from '../../models/scrum.models';
import { LeaveActions } from './leaves.actions';

export interface LeavesState {
  leaves: TeamLeave[];
  holidays: PublicHoliday[];
  capacity: SprintCapacity | null;
  loading: boolean;
  error: string | null;
}

export const initialLeavesState: LeavesState = {
  leaves: [],
  holidays: [],
  capacity: null,
  loading: false,
  error: null
};

const byDate = (left: PublicHoliday, right: PublicHoliday) => left.date.localeCompare(right.date) || left.location.localeCompare(right.location);

export const leavesReducer = createReducer(
  initialLeavesState,
  on(LeaveActions.loadLeaves, state => ({ ...state, loading: true, error: null })),
  on(LeaveActions.loadLeavesSuccess, (state, { leaves }) => ({ ...state, leaves, loading: false })),
  on(LeaveActions.loadLeavesFailure, (state, { error }) => ({ ...state, loading: false, error })),
  on(LeaveActions.loadCapacitySuccess, (state, { capacity }) => ({ ...state, capacity })),
  on(LeaveActions.submitLeaveSuccess, (state, { leave }) => ({
    ...state,
    leaves: [leave, ...state.leaves]
  })),
  on(LeaveActions.updateLeaveSuccess, (state, { leave }) => ({
    ...state,
    leaves: state.leaves.map(leaveItem => leaveItem.id === leave.id ? leave : leaveItem)
  })),
  on(LeaveActions.deleteLeaveSuccess, (state, { id }) => ({
    ...state,
    leaves: state.leaves.filter(leaveItem => leaveItem.id !== id)
  })),
  on(LeaveActions.loadHolidaysSuccess, (state, { holidays }) => ({ ...state, holidays })),
  on(LeaveActions.loadHolidaysFailure, (state, { error }) => ({ ...state, error })),
  on(LeaveActions.addHolidaysSuccess, (state, { holidays }) => {
    // A day that was there already comes back with its new name.
    const added = new Set(holidays.map(({ id }) => id));
    return { ...state, holidays: [...state.holidays.filter(({ id }) => !added.has(id)), ...holidays].sort(byDate) };
  }),
  on(LeaveActions.deleteHolidaySuccess, (state, { id }) => ({ ...state, holidays: state.holidays.filter(holiday => holiday.id !== id) }))
);
