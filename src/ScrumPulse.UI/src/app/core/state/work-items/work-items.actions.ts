import { createActionGroup, emptyProps, props } from '@ngrx/store';
import { PullRequestLink, WorkItem } from '../../models/scrum.models';
import { QualityGatesRequest, WorkItemRequest } from '../../models/requests';

export const WorkItemActions = createActionGroup({
  source: 'Work Items Feature',
  events: {
    'Load Work Items': emptyProps(),
    'Load Work Items Success': props<{ items: WorkItem[] }>(),
    'Load Work Items Failure': props<{ error: string }>(),

    'Create Work Item': props<{ item: WorkItemRequest }>(),
    'Create Work Item Success': props<{ item: WorkItem }>(),

    'Update Work Item': props<{ id: string; item: WorkItemRequest }>(),
    'Update Work Item Success': props<{ item: WorkItem }>(),

    'Delete Work Item': props<{ id: string }>(),
    'Delete Work Item Success': props<{ id: string }>(),

    'Advance Work Item Stage': props<{ id: string; targetStatus: string; pullRequest?: PullRequestLink }>(),
    'Advance Work Item Stage Success': props<{ item: WorkItem }>(),

    'Update Quality Gates': props<{ id: string; gates: QualityGatesRequest }>(),
    'Update Quality Gates Success': props<{ item: WorkItem }>()
  }
});
