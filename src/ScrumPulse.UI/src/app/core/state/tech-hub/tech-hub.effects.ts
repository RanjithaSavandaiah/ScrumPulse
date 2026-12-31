import { inject, Service } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Actions, createEffect, ofType } from '@ngrx/effects';
import { forkJoin, of } from 'rxjs';
import { catchError, map, mergeMap, switchMap } from 'rxjs/operators';
import { TechHubActions } from './tech-hub.actions';
import { TechDebtItem, TechTalkLog } from '../../models/scrum.models';
import { NotificationService } from '../../services/notification.service';
import { saveFailed } from '../save-failed';

@Service({ autoProvided: false })
export class TechHubEffects {
  private actions$ = inject(Actions);
  private http = inject(HttpClient);
  private notification = inject(NotificationService);
  private apiUrl = '/api';

  loadTechHub$ = createEffect(() =>
    this.actions$.pipe(
      ofType(TechHubActions.loadTechHub),
      switchMap(() =>
        forkJoin({
          techDebt: this.http.get<TechDebtItem[]>(`${this.apiUrl}/techhub/tech-debt`).pipe(
            catchError(error => {
              console.error('[TechHubEffects] Failed to load tech debt items:', error);
              return of([]);
            })
          ),
          techTalks: this.http.get<TechTalkLog[]>(`${this.apiUrl}/techhub/tech-talks`).pipe(
            catchError(error => {
              console.error('[TechHubEffects] Failed to load tech talks:', error);
              return of([]);
            })
          )
        }).pipe(
          map(response => TechHubActions.loadTechHubSuccess({ techDebt: response.techDebt, techTalks: response.techTalks }))
        )
      )
    )
  );

  createTechDebt$ = createEffect(() =>
    this.actions$.pipe(
      ofType(TechHubActions.createTechDebt),
      mergeMap(({ item }) =>
        this.http.post<TechDebtItem>(`${this.apiUrl}/techhub/tech-debt`, item).pipe(
          map(saved => TechHubActions.createTechDebtSuccess({ item: saved })),
          catchError(saveFailed(this.notification, 'Tech Debt Not Saved', TechHubActions.createTechDebtSuccess))
        )
      )
    )
  );

  updateTechDebt$ = createEffect(() =>
    this.actions$.pipe(
      ofType(TechHubActions.updateTechDebt),
      mergeMap(({ id, item }) =>
        this.http.put<TechDebtItem>(`${this.apiUrl}/techhub/tech-debt/${id}`, item).pipe(
          map(saved => TechHubActions.updateTechDebtSuccess({ item: saved })),
          catchError(saveFailed(this.notification, 'Tech Debt Not Saved', TechHubActions.updateTechDebtSuccess))
        )
      )
    )
  );

  deleteTechDebt$ = createEffect(() =>
    this.actions$.pipe(
      ofType(TechHubActions.deleteTechDebt),
      mergeMap(({ id }) =>
        this.http.delete(`${this.apiUrl}/techhub/tech-debt/${id}`).pipe(
          map(() => TechHubActions.deleteTechDebtSuccess({ id })),
          catchError(saveFailed(this.notification, 'Tech Debt Not Deleted', TechHubActions.deleteTechDebtSuccess))
        )
      )
    )
  );

  resolveTechDebt$ = createEffect(() =>
    this.actions$.pipe(
      ofType(TechHubActions.resolveTechDebt),
      mergeMap(({ id, status }) =>
        this.http.post<TechDebtItem>(`${this.apiUrl}/techhub/tech-debt/${id}/resolve`, { status }).pipe(
          map(saved => TechHubActions.resolveTechDebtSuccess({ item: saved })),
          catchError(saveFailed(this.notification, 'Tech Debt Not Updated', TechHubActions.resolveTechDebtSuccess))
        )
      )
    )
  );

  logTechTalk$ = createEffect(() =>
    this.actions$.pipe(
      ofType(TechHubActions.logTechTalk),
      mergeMap(({ log }) =>
        this.http.post<TechTalkLog>(`${this.apiUrl}/techhub/tech-talks`, log).pipe(
          map(saved => TechHubActions.logTechTalkSuccess({ log: saved })),
          catchError(saveFailed(this.notification, 'Tech Talk Not Saved', TechHubActions.logTechTalkSuccess))
        )
      )
    )
  );

  updateTechTalk$ = createEffect(() =>
    this.actions$.pipe(
      ofType(TechHubActions.updateTechTalk),
      mergeMap(({ id, log }) =>
        this.http.put<TechTalkLog>(`${this.apiUrl}/techhub/tech-talks/${id}`, log).pipe(
          map(saved => TechHubActions.updateTechTalkSuccess({ log: saved })),
          catchError(saveFailed(this.notification, 'Tech Talk Not Saved', TechHubActions.updateTechTalkSuccess))
        )
      )
    )
  );

  deleteTechTalk$ = createEffect(() =>
    this.actions$.pipe(
      ofType(TechHubActions.deleteTechTalk),
      mergeMap(({ id }) =>
        this.http.delete(`${this.apiUrl}/techhub/tech-talks/${id}`).pipe(
          map(() => TechHubActions.deleteTechTalkSuccess({ id })),
          catchError(saveFailed(this.notification, 'Tech Talk Not Deleted', TechHubActions.deleteTechTalkSuccess))
        )
      )
    )
  );
}
