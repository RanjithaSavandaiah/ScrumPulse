import { ActionCreator, createActionGroup, props } from '@ngrx/store';
import { Observable, of } from 'rxjs';
import { NotificationService } from '../services/notification.service';

export const SaveActions = createActionGroup({
  source: 'Saving',
  events: {
    /** `expected` is the success action that was hoped for. */
    'Save Failed': props<{ expected: string }>()
  }
});

export const saveFailed =
  (notification: NotificationService, title: string, success: ActionCreator) =>
  (failure: Error): Observable<ReturnType<typeof SaveActions.saveFailed>> => {
    notification.showError(title, failure.message, 'alert-triangle');
    return of(SaveActions.saveFailed({ expected: success.type }));
  };
