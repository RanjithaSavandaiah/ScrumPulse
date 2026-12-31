import { inject, Service } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Actions, createEffect, ofType } from '@ngrx/effects';
import { of } from 'rxjs';
import { catchError, map, mergeMap, switchMap } from 'rxjs/operators';
import { StandupActions } from './standups.actions';
import { DailyStandup } from '../../models/scrum.models';
import { NotificationService } from '../../services/notification.service';
import { saveFailed } from '../save-failed';

@Service({ autoProvided: false })
export class StandupsEffects {
  private actions$ = inject(Actions);
  private http = inject(HttpClient);
  private notification = inject(NotificationService);
  private apiUrl = '/api';

  loadStandups$ = createEffect(() =>
    this.actions$.pipe(
      ofType(StandupActions.loadStandups),
      switchMap(() =>
        this.http.get<DailyStandup[]>(`${this.apiUrl}/standups`).pipe(
          map(standups => StandupActions.loadStandupsSuccess({ standups })),
          catchError(error => of(StandupActions.loadStandupsFailure({ error: error.message })))
        )
      )
    )
  );

  submitStandup$ = createEffect(() =>
    this.actions$.pipe(
      ofType(StandupActions.submitStandup),
      mergeMap(({ standup }) =>
        this.http.post<DailyStandup>(`${this.apiUrl}/standups`, standup).pipe(
          map(saved => StandupActions.submitStandupSuccess({ standup: saved })),
          catchError(saveFailed(this.notification, 'Standup Not Saved', StandupActions.submitStandupSuccess))
        )
      )
    )
  );

  updateStandup$ = createEffect(() =>
    this.actions$.pipe(
      ofType(StandupActions.updateStandup),
      mergeMap(({ id, standup }) =>
        this.http.put<DailyStandup>(`${this.apiUrl}/standups/${id}`, standup).pipe(
          map(updated => StandupActions.updateStandupSuccess({ standup: updated })),
          catchError(saveFailed(this.notification, 'Standup Not Saved', StandupActions.updateStandupSuccess))
        )
      )
    )
  );

  deleteStandup$ = createEffect(() =>
    this.actions$.pipe(
      ofType(StandupActions.deleteStandup),
      mergeMap(({ id }) =>
        this.http.delete(`${this.apiUrl}/standups/${id}`).pipe(
          map(() => StandupActions.deleteStandupSuccess({ id })),
          catchError(saveFailed(this.notification, 'Standup Not Deleted', StandupActions.deleteStandupSuccess))
        )
      )
    )
  );
}
