import { inject, Service } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Actions, createEffect, ofType } from '@ngrx/effects';
import { concat, of } from 'rxjs';
import { catchError, map, mergeMap, switchMap } from 'rxjs/operators';
import { KudosActions } from './kudos.actions';
import { KudosCard } from '../../models/scrum.models';
import { NotificationService } from '../../services/notification.service';
import { saveFailed } from '../save-failed';

@Service({ autoProvided: false })
export class KudosEffects {
  private actions$ = inject(Actions);
  private http = inject(HttpClient);
  private notification = inject(NotificationService);
  private apiUrl = '/api';

  loadKudos$ = createEffect(() =>
    this.actions$.pipe(
      ofType(KudosActions.loadKudos),
      switchMap(() =>
        this.http.get<KudosCard[]>(`${this.apiUrl}/kudos`).pipe(
          map(kudos => KudosActions.loadKudosSuccess({ kudos })),
          catchError(error => of(KudosActions.loadKudosFailure({ error: error.message })))
        )
      )
    )
  );

  giveKudos$ = createEffect(() =>
    this.actions$.pipe(
      ofType(KudosActions.giveKudos),
      mergeMap(({ kudos }) =>
        this.http.post<KudosCard>(`${this.apiUrl}/kudos`, kudos).pipe(
          map(saved => KudosActions.giveKudosSuccess({ kudos: saved })),
          catchError(saveFailed(this.notification, 'Kudos Not Sent', KudosActions.giveKudosSuccess))
        )
      )
    )
  );

  addKudosReaction$ = createEffect(() =>
    this.actions$.pipe(
      ofType(KudosActions.addKudosReaction),
      mergeMap(({ id, reactionKey }) =>
        this.http.post<KudosCard>(`${this.apiUrl}/kudos/${id}/react`, { reactionType: reactionKey }).pipe(
          map(updated => KudosActions.addKudosReactionSuccess({ kudos: updated })),
          // The reaction is on screen already, so load the real number.
          catchError(error => concat(saveFailed(this.notification, 'Reaction Not Saved', KudosActions.addKudosReactionSuccess)(error), of(KudosActions.loadKudos())))
        )
      )
    )
  );
}
