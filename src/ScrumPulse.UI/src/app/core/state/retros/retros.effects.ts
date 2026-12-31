import { inject, Service } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Actions, createEffect, ofType } from '@ngrx/effects';
import { concat, forkJoin, of } from 'rxjs';
import { catchError, map, mergeMap, switchMap } from 'rxjs/operators';
import { RetroActions } from './retros.actions';
import { RetroActionItem, RetroCard } from '../../models/scrum.models';
import { NotificationService } from '../../services/notification.service';
import { saveFailed } from '../save-failed';

@Service({ autoProvided: false })
export class RetrosEffects {
  private actions$ = inject(Actions);
  private http = inject(HttpClient);
  private notification = inject(NotificationService);
  private apiUrl = '/api';

  loadRetros$ = createEffect(() =>
    this.actions$.pipe(
      ofType(RetroActions.loadRetros),
      switchMap(() =>
        forkJoin({
          cards: this.http.get<RetroCard[]>(`${this.apiUrl}/retrospectives/cards`).pipe(
            catchError(error => {
              console.error('[RetrosEffects] Failed to load retro cards:', error);
              return of([]);
            })
          ),
          actions: this.http.get<RetroActionItem[]>(`${this.apiUrl}/retrospectives/actions`).pipe(
            catchError(error => {
              console.error('[RetrosEffects] Failed to load retro actions:', error);
              return of([]);
            })
          )
        }).pipe(
          map(response => RetroActions.loadRetrosSuccess({ cards: response.cards, actions: response.actions }))
        )
      )
    )
  );

  createRetroCard$ = createEffect(() =>
    this.actions$.pipe(
      ofType(RetroActions.createRetroCard),
      mergeMap(({ card }) =>
        this.http.post<RetroCard>(`${this.apiUrl}/retrospectives/cards`, card).pipe(
          map(saved => RetroActions.createRetroCardSuccess({ card: saved })),
          catchError(saveFailed(this.notification, 'Retro Card Not Saved', RetroActions.createRetroCardSuccess))
        )
      )
    )
  );

  updateRetroCard$ = createEffect(() =>
    this.actions$.pipe(
      ofType(RetroActions.updateRetroCard),
      mergeMap(({ id, card }) =>
        this.http.put<RetroCard>(`${this.apiUrl}/retrospectives/cards/${id}`, card).pipe(
          map(saved => RetroActions.updateRetroCardSuccess({ card: saved })),
          catchError(saveFailed(this.notification, 'Retro Card Not Saved', RetroActions.updateRetroCardSuccess))
        )
      )
    )
  );

  deleteRetroCard$ = createEffect(() =>
    this.actions$.pipe(
      ofType(RetroActions.deleteRetroCard),
      mergeMap(({ id }) =>
        this.http.delete(`${this.apiUrl}/retrospectives/cards/${id}`).pipe(
          map(() => RetroActions.deleteRetroCardSuccess({ id })),
          catchError(saveFailed(this.notification, 'Retro Card Not Deleted', RetroActions.deleteRetroCardSuccess))
        )
      )
    )
  );

  voteRetroCard$ = createEffect(() =>
    this.actions$.pipe(
      ofType(RetroActions.voteRetroCard),
      mergeMap(({ id }) =>
        this.http.post<RetroCard>(`${this.apiUrl}/retrospectives/cards/${id}/vote`, {}).pipe(
          map(updated => RetroActions.voteRetroCardSuccess({ card: updated })),
          // The vote is on screen already, so load the real number.
          catchError(error => concat(saveFailed(this.notification, 'Vote Not Counted', RetroActions.voteRetroCardSuccess)(error), of(RetroActions.loadRetros())))
        )
      )
    )
  );

  createRetroAction$ = createEffect(() =>
    this.actions$.pipe(
      ofType(RetroActions.createRetroAction),
      mergeMap(({ action }) =>
        this.http.post<RetroActionItem>(`${this.apiUrl}/retrospectives/actions`, action).pipe(
          map(saved => RetroActions.createRetroActionSuccess({ action: saved })),
          catchError(saveFailed(this.notification, 'Action Item Not Saved', RetroActions.createRetroActionSuccess))
        )
      )
    )
  );

  updateRetroAction$ = createEffect(() =>
    this.actions$.pipe(
      ofType(RetroActions.updateRetroAction),
      mergeMap(({ id, action }) =>
        this.http.put<RetroActionItem>(`${this.apiUrl}/retrospectives/actions/${id}`, action).pipe(
          map(saved => RetroActions.updateRetroActionSuccess({ action: saved })),
          catchError(saveFailed(this.notification, 'Action Item Not Saved', RetroActions.updateRetroActionSuccess))
        )
      )
    )
  );

  deleteRetroAction$ = createEffect(() =>
    this.actions$.pipe(
      ofType(RetroActions.deleteRetroAction),
      mergeMap(({ id }) =>
        this.http.delete(`${this.apiUrl}/retrospectives/actions/${id}`).pipe(
          map(() => RetroActions.deleteRetroActionSuccess({ id })),
          catchError(saveFailed(this.notification, 'Action Item Not Deleted', RetroActions.deleteRetroActionSuccess))
        )
      )
    )
  );

  toggleRetroAction$ = createEffect(() =>
    this.actions$.pipe(
      ofType(RetroActions.toggleRetroAction),
      mergeMap(({ id }) =>
        this.http.post<RetroActionItem>(`${this.apiUrl}/retrospectives/actions/${id}/toggle`, {}).pipe(
          map(updated => RetroActions.toggleRetroActionSuccess({ action: updated })),
          catchError(saveFailed(this.notification, 'Action Item Not Saved', RetroActions.toggleRetroActionSuccess))
        )
      )
    )
  );
}
