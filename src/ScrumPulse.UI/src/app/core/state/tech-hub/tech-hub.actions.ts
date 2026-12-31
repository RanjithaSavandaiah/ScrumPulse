import { createActionGroup, emptyProps, props } from '@ngrx/store';
import { TechDebtItem, TechTalkLog } from '../../models/scrum.models';
import { TechDebtRequest, TechTalkRequest } from '../../models/requests';

export const TechHubActions = createActionGroup({
  source: 'Tech Hub Feature',
  events: {
    'Load Tech Hub': emptyProps(),
    'Load Tech Hub Success': props<{ techDebt: TechDebtItem[]; techTalks: TechTalkLog[] }>(),

    'Create Tech Debt': props<{ item: TechDebtRequest }>(),
    'Create Tech Debt Success': props<{ item: TechDebtItem }>(),

    'Update Tech Debt': props<{ id: string; item: TechDebtRequest }>(),
    'Update Tech Debt Success': props<{ item: TechDebtItem }>(),

    'Delete Tech Debt': props<{ id: string }>(),
    'Delete Tech Debt Success': props<{ id: string }>(),

    'Resolve Tech Debt': props<{ id: string; status: string }>(),
    'Resolve Tech Debt Success': props<{ item: TechDebtItem }>(),

    'Log Tech Talk': props<{ log: TechTalkRequest }>(),
    'Log Tech Talk Success': props<{ log: TechTalkLog }>(),

    'Update Tech Talk': props<{ id: string; log: TechTalkRequest }>(),
    'Update Tech Talk Success': props<{ log: TechTalkLog }>(),

    'Delete Tech Talk': props<{ id: string }>(),
    'Delete Tech Talk Success': props<{ id: string }>()
  }
});
