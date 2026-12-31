import { inject, Service } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Actions, createEffect, ofType } from '@ngrx/effects';
import { of } from 'rxjs';
import { catchError, map, mergeMap, switchMap } from 'rxjs/operators';
import { LeaveActions } from './leaves.actions';
import { SprintCapacity, TeamLeave } from '../../models/scrum.models';
import { NotificationService } from '../../services/notification.service';
import { saveFailed } from '../save-failed';

@Service({ autoProvided: false })
export class LeavesEffects {
  private actions$ = inject(Actions);
  private http = inject(HttpClient);
  private notification = inject(NotificationService);
  private apiUrl = '/api';

  loadLeaves$ = createEffect(() =>
    this.actions$.pipe(
      ofType(LeaveActions.loadLeaves),
      switchMap(() =>
        this.http.get<TeamLeave[]>(`${this.apiUrl}/leaves`).pipe(
          map(leaves => LeaveActions.loadLeavesSuccess({ leaves })),
          catchError(error => of(LeaveActions.loadLeavesFailure({ error: error.message })))
        )
      )
    )
  );

  loadCapacity$ = createEffect(() =>
    this.actions$.pipe(
      ofType(LeaveActions.loadCapacity),
      switchMap(({ sprintId }) =>
        this.http.get<SprintCapacity>(`${this.apiUrl}/leaves/capacity/${sprintId}`).pipe(
          map(capacity => LeaveActions.loadCapacitySuccess({ capacity })),
          catchError(error => of(LeaveActions.loadCapacityFailure({ error: error.message })))
        )
      )
    )
  );

  submitLeave$ = createEffect(() =>
    this.actions$.pipe(
      ofType(LeaveActions.submitLeave),
      mergeMap(({ leave }) =>
        this.http.post<TeamLeave>(`${this.apiUrl}/leaves`, leave).pipe(
          map(saved => LeaveActions.submitLeaveSuccess({ leave: saved })),
          catchError(saveFailed(this.notification, 'Leave Not Saved', LeaveActions.submitLeaveSuccess))
        )
      )
    )
  );

  updateLeave$ = createEffect(() =>
    this.actions$.pipe(
      ofType(LeaveActions.updateLeave),
      mergeMap(({ id, leave }) =>
        this.http.put<TeamLeave>(`${this.apiUrl}/leaves/${id}`, leave).pipe(
          map(updated => LeaveActions.updateLeaveSuccess({ leave: updated })),
          catchError(saveFailed(this.notification, 'Leave Not Saved', LeaveActions.updateLeaveSuccess))
        )
      )
    )
  );

  deleteLeave$ = createEffect(() =>
    this.actions$.pipe(
      ofType(LeaveActions.deleteLeave),
      mergeMap(({ id }) =>
        this.http.delete(`${this.apiUrl}/leaves/${id}`).pipe(
          map(() => LeaveActions.deleteLeaveSuccess({ id })),
          catchError(saveFailed(this.notification, 'Leave Not Cancelled', LeaveActions.deleteLeaveSuccess))
        )
      )
    )
  );
}
