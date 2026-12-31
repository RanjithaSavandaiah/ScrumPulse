import { inject, Service } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Actions, createEffect, ofType } from '@ngrx/effects';
import { of } from 'rxjs';
import { catchError, map, mergeMap, switchMap } from 'rxjs/operators';
import { BlockerActions } from './blockers.actions';
import { Blocker } from '../../models/scrum.models';
import { NotificationService } from '../../services/notification.service';
import { saveFailed } from '../save-failed';

@Service({ autoProvided: false })
export class BlockersEffects {
  private actions$ = inject(Actions);
  private http = inject(HttpClient);
  private notification = inject(NotificationService);
  private apiUrl = '/api';

  loadBlockers$ = createEffect(() =>
    this.actions$.pipe(
      ofType(BlockerActions.loadBlockers),
      switchMap(() =>
        this.http.get<Blocker[]>(`${this.apiUrl}/blockers`).pipe(
          map(blockers => BlockerActions.loadBlockersSuccess({ blockers })),
          catchError(error => of(BlockerActions.loadBlockersFailure({ error: error.message })))
        )
      )
    )
  );

  createBlocker$ = createEffect(() =>
    this.actions$.pipe(
      ofType(BlockerActions.createBlocker),
      mergeMap(({ blocker }) =>
        this.http.post<Blocker>(`${this.apiUrl}/blockers`, blocker).pipe(
          map(created => BlockerActions.createBlockerSuccess({ blocker: created })),
          catchError(saveFailed(this.notification, 'Blocker Not Saved', BlockerActions.createBlockerSuccess))
        )
      )
    )
  );

  updateBlocker$ = createEffect(() =>
    this.actions$.pipe(
      ofType(BlockerActions.updateBlocker),
      mergeMap(({ id, blocker }) =>
        this.http.put<Blocker>(`${this.apiUrl}/blockers/${id}`, blocker).pipe(
          map(updated => BlockerActions.updateBlockerSuccess({ blocker: updated })),
          catchError(saveFailed(this.notification, 'Blocker Not Saved', BlockerActions.updateBlockerSuccess))
        )
      )
    )
  );

  deleteBlocker$ = createEffect(() =>
    this.actions$.pipe(
      ofType(BlockerActions.deleteBlocker),
      mergeMap(({ id }) =>
        this.http.delete(`${this.apiUrl}/blockers/${id}`).pipe(
          map(() => BlockerActions.deleteBlockerSuccess({ id })),
          catchError(saveFailed(this.notification, 'Blocker Not Deleted', BlockerActions.deleteBlockerSuccess))
        )
      )
    )
  );

  resolveBlocker$ = createEffect(() =>
    this.actions$.pipe(
      ofType(BlockerActions.resolveBlocker),
      mergeMap(({ id, notes, blockedHours }) =>
        this.http.post<Blocker>(`${this.apiUrl}/blockers/${id}/resolve`, { resolutionNotes: notes || '', blockedHours }).pipe(
          map(resolved => BlockerActions.resolveBlockerSuccess({ blocker: resolved })),
          catchError(saveFailed(this.notification, 'Blocker Not Resolved', BlockerActions.resolveBlockerSuccess))
        )
      )
    )
  );
}
