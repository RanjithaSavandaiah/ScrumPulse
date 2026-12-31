import { inject, Service } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Actions, createEffect, ofType } from '@ngrx/effects';
import { of } from 'rxjs';
import { catchError, map, mergeMap, switchMap } from 'rxjs/operators';
import { SprintActions } from './sprints.actions';
import { Sprint } from '../../models/scrum.models';
import { NotificationService } from '../../services/notification.service';
import { saveFailed } from '../save-failed';

@Service({ autoProvided: false })
export class SprintsEffects {
  private actions$ = inject(Actions);
  private http = inject(HttpClient);
  private notification = inject(NotificationService);
  private apiUrl = '/api';

  loadSprints$ = createEffect(() =>
    this.actions$.pipe(
      ofType(SprintActions.loadSprints),
      switchMap(() =>
        this.http.get<Sprint[]>(`${this.apiUrl}/sprints`).pipe(
          map(sprints => SprintActions.loadSprintsSuccess({ sprints })),
          catchError(error => of(SprintActions.loadSprintsFailure({ error: error.message })))
        )
      )
    )
  );

  createSprint$ = createEffect(() =>
    this.actions$.pipe(
      ofType(SprintActions.createSprint),
      mergeMap(({ sprint }) =>
        this.http.post<Sprint>(`${this.apiUrl}/sprints`, sprint).pipe(
          map(created => SprintActions.createSprintSuccess({ sprint: created })),
          catchError(saveFailed(this.notification, 'Sprint Validation Error', SprintActions.createSprintSuccess))
        )
      )
    )
  );

  updateSprint$ = createEffect(() =>
    this.actions$.pipe(
      ofType(SprintActions.updateSprint),
      mergeMap(({ id, sprint }) =>
        this.http.put<Sprint>(`${this.apiUrl}/sprints/${id}`, sprint).pipe(
          map(updated => SprintActions.updateSprintSuccess({ sprint: updated })),
          catchError(saveFailed(this.notification, 'Sprint Update Failed', SprintActions.updateSprintSuccess))
        )
      )
    )
  );

  activateSprint$ = createEffect(() =>
    this.actions$.pipe(
      ofType(SprintActions.activateSprint),
      mergeMap(({ sprintId }) =>
        this.http.post<Sprint>(`${this.apiUrl}/sprints/${sprintId}/activate`, {}).pipe(
          map(active => SprintActions.activateSprintSuccess({ sprint: active })),
          catchError(saveFailed(this.notification, 'Sprint Activation Failed', SprintActions.activateSprintSuccess))
        )
      )
    )
  );

  deleteSprint$ = createEffect(() =>
    this.actions$.pipe(
      ofType(SprintActions.deleteSprint),
      mergeMap(({ sprintId }) =>
        this.http.delete(`${this.apiUrl}/sprints/${sprintId}`).pipe(
          map(() => SprintActions.deleteSprintSuccess({ sprintId })),
          catchError(saveFailed(this.notification, 'Sprint Delete Failed', SprintActions.deleteSprintSuccess))
        )
      )
    )
  );
}
