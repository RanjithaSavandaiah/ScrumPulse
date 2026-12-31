import { inject, Service } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Actions, createEffect, ofType } from '@ngrx/effects';
import { of } from 'rxjs';
import { catchError, exhaustMap, groupBy, map, mergeMap, switchMap } from 'rxjs/operators';
import { WorkItemActions } from './work-items.actions';
import { WorkItem } from '../../models/scrum.models';
import { NotificationService } from '../../services/notification.service';
import { saveFailed } from '../save-failed';

@Service({ autoProvided: false })
export class WorkItemsEffects {
  private actions$ = inject(Actions);
  private http = inject(HttpClient);
  private notification = inject(NotificationService);
  private apiUrl = '/api';

  loadWorkItems$ = createEffect(() =>
    this.actions$.pipe(
      ofType(WorkItemActions.loadWorkItems),
      switchMap(() =>
        this.http.get<WorkItem[]>(`${this.apiUrl}/workitems`).pipe(
          map(items => WorkItemActions.loadWorkItemsSuccess({ items })),
          catchError(error => of(WorkItemActions.loadWorkItemsFailure({ error: error.message })))
        )
      )
    )
  );

  createWorkItem$ = createEffect(() =>
    this.actions$.pipe(
      ofType(WorkItemActions.createWorkItem),
      mergeMap(({ item }) =>
        this.http.post<WorkItem>(`${this.apiUrl}/workitems`, item).pipe(
          map(created => WorkItemActions.createWorkItemSuccess({ item: created })),
          catchError(saveFailed(this.notification, 'Work Item Not Saved', WorkItemActions.createWorkItemSuccess))
        )
      )
    )
  );

  updateWorkItem$ = createEffect(() =>
    this.actions$.pipe(
      ofType(WorkItemActions.updateWorkItem),
      mergeMap(({ id, item }) =>
        this.http.put<WorkItem>(`${this.apiUrl}/workitems/${id}`, item).pipe(
          map(updated => WorkItemActions.updateWorkItemSuccess({ item: updated })),
          catchError(saveFailed(this.notification, 'Work Item Not Saved', WorkItemActions.updateWorkItemSuccess))
        )
      )
    )
  );

  deleteWorkItem$ = createEffect(() =>
    this.actions$.pipe(
      ofType(WorkItemActions.deleteWorkItem),
      mergeMap(({ id }) =>
        this.http.delete(`${this.apiUrl}/workitems/${id}`).pipe(
          map(() => WorkItemActions.deleteWorkItemSuccess({ id })),
          catchError(saveFailed(this.notification, 'Work Item Not Deleted', WorkItemActions.deleteWorkItemSuccess))
        )
      )
    )
  );

  advanceStage$ = createEffect(() =>
    this.actions$.pipe(
      ofType(WorkItemActions.advanceWorkItemStage),
      groupBy(({ id }) => id),
      mergeMap(item$ =>
        item$.pipe(
          // Ignores a second click while saving.
          exhaustMap(({ id, targetStatus, pullRequest }) =>
            this.http.post<WorkItem>(`${this.apiUrl}/workitems/${id}/advance-stage`, { targetStatus, ...pullRequest }).pipe(
              map(updated => WorkItemActions.advanceWorkItemStageSuccess({ item: updated })),
              catchError(saveFailed(this.notification, 'Stage Not Changed', WorkItemActions.advanceWorkItemStageSuccess))
            )
          )
        )
      )
    )
  );

  updateQualityGates$ = createEffect(() =>
    this.actions$.pipe(
      ofType(WorkItemActions.updateQualityGates),
      mergeMap(({ id, gates }) =>
        this.http.post<WorkItem>(`${this.apiUrl}/workitems/${id}/quality-gates`, gates).pipe(
          map(updated => WorkItemActions.updateQualityGatesSuccess({ item: updated })),
          catchError(saveFailed(this.notification, 'Quality Gates Not Saved', WorkItemActions.updateQualityGatesSuccess))
        )
      )
    )
  );
}
