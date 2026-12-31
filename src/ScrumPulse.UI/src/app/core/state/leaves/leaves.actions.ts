import { createActionGroup, emptyProps, props } from '@ngrx/store';
import { PublicHoliday, SprintCapacity, TeamLeave } from '../../models/scrum.models';
import { HolidaysRequest, LeaveRequest } from '../../models/requests';

export const LeaveActions = createActionGroup({
  source: 'Leaves Feature',
  events: {
    'Load Leaves': emptyProps(),
    'Load Leaves Success': props<{ leaves: TeamLeave[] }>(),
    'Load Leaves Failure': props<{ error: string }>(),

    'Load Capacity': props<{ sprintId: string }>(),
    'Load Capacity Success': props<{ capacity: SprintCapacity | null }>(),
    'Load Capacity Failure': props<{ error: string }>(),

    'Submit Leave': props<{ leave: LeaveRequest }>(),
    'Submit Leave Success': props<{ leave: TeamLeave }>(),

    'Update Leave': props<{ id: string; leave: LeaveRequest }>(),
    'Update Leave Success': props<{ leave: TeamLeave }>(),

    'Delete Leave': props<{ id: string }>(),
    'Delete Leave Success': props<{ id: string }>(),

    'Load Holidays': emptyProps(),
    'Load Holidays Success': props<{ holidays: PublicHoliday[] }>(),
    'Load Holidays Failure': props<{ error: string }>(),

    'Add Holidays': props<{ request: HolidaysRequest }>(),
    'Add Holidays Success': props<{ holidays: PublicHoliday[] }>(),

    'Delete Holiday': props<{ id: string }>(),
    'Delete Holiday Success': props<{ id: string }>()
  }
});
