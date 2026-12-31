import { createActionGroup, emptyProps, props } from '@ngrx/store';
import { RetroActionItem, RetroCard } from '../../models/scrum.models';
import { RetroActionRequest, RetroCardRequest } from '../../models/requests';

export const RetroActions = createActionGroup({
  source: 'Retros Feature',
  events: {
    'Load Retros': emptyProps(),
    'Load Retros Success': props<{ cards: RetroCard[]; actions: RetroActionItem[] }>(),

    'Create Retro Card': props<{ card: RetroCardRequest }>(),
    'Create Retro Card Success': props<{ card: RetroCard }>(),

    'Update Retro Card': props<{ id: string; card: RetroCardRequest }>(),
    'Update Retro Card Success': props<{ card: RetroCard }>(),

    'Delete Retro Card': props<{ id: string }>(),
    'Delete Retro Card Success': props<{ id: string }>(),

    'Vote Retro Card': props<{ id: string }>(),
    'Vote Retro Card Success': props<{ card: RetroCard }>(),

    'Create Retro Action': props<{ action: RetroActionRequest }>(),
    'Create Retro Action Success': props<{ action: RetroActionItem }>(),

    'Update Retro Action': props<{ id: string; action: RetroActionRequest }>(),
    'Update Retro Action Success': props<{ action: RetroActionItem }>(),

    'Delete Retro Action': props<{ id: string }>(),
    'Delete Retro Action Success': props<{ id: string }>(),

    'Toggle Retro Action': props<{ id: string }>(),
    'Toggle Retro Action Success': props<{ action: RetroActionItem }>()
  }
});
