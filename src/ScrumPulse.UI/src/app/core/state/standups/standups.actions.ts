import { createActionGroup, emptyProps, props } from '@ngrx/store';
import { DailyStandup } from '../../models/scrum.models';
import { StandupRequest } from '../../models/requests';

export const StandupActions = createActionGroup({
  source: 'Standups Feature',
  events: {
    'Load Standups': emptyProps(),
    'Load Standups Success': props<{ standups: DailyStandup[] }>(),
    'Load Standups Failure': props<{ error: string }>(),

    'Submit Standup': props<{ standup: StandupRequest }>(),
    'Submit Standup Success': props<{ standup: DailyStandup }>(),

    'Update Standup': props<{ id: string; standup: StandupRequest }>(),
    'Update Standup Success': props<{ standup: DailyStandup }>(),

    'Delete Standup': props<{ id: string }>(),
    'Delete Standup Success': props<{ id: string }>()
  }
});
