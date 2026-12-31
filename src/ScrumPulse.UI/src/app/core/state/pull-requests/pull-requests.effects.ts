import { inject, Service } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Actions, createEffect, ofType } from '@ngrx/effects';
import { of } from 'rxjs';
import { catchError, map, mergeMap, switchMap } from 'rxjs/operators';
import { PullRequestActions } from './pull-requests.actions';
import { DeveloperPrMetrics, PullRequestLog } from '../../models/scrum.models';
import { NotificationService } from '../../services/notification.service';
import { saveFailed } from '../save-failed';

@Service({ autoProvided: false })
export class PullRequestsEffects {
  private actions$ = inject(Actions);
  private http = inject(HttpClient);
  private notification = inject(NotificationService);
  private apiUrl = '/api';

  loadPullRequests$ = createEffect(() =>
    this.actions$.pipe(
      ofType(PullRequestActions.loadPullRequests),
      switchMap(() =>
        this.http.get<PullRequestLog[]>(`${this.apiUrl}/pullrequests`).pipe(
          map(prLogs => PullRequestActions.loadPullRequestsSuccess({ prLogs })),
          catchError(error => of(PullRequestActions.loadPullRequestsFailure({ error: error.message })))
        )
      )
    )
  );

  loadDeveloperPrMetrics$ = createEffect(() =>
    this.actions$.pipe(
      ofType(PullRequestActions.loadDeveloperPrMetrics),
      switchMap(() =>
        this.http.get<DeveloperPrMetrics[]>(`${this.apiUrl}/pullrequests/developer-metrics`).pipe(
          map(metrics => PullRequestActions.loadDeveloperPrMetricsSuccess({ metrics })),
          catchError(error => of(PullRequestActions.loadDeveloperPrMetricsFailure({ error: error.message })))
        )
      )
    )
  );

  createPullRequestLog$ = createEffect(() =>
    this.actions$.pipe(
      ofType(PullRequestActions.createPullRequestLog),
      mergeMap(({ request }) =>
        this.http.post<PullRequestLog>(`${this.apiUrl}/pullrequests`, request).pipe(
          map(created => PullRequestActions.createPullRequestLogSuccess({ log: created })),
          catchError(saveFailed(this.notification, 'Pull Request Not Logged', PullRequestActions.createPullRequestLogSuccess))
        )
      )
    )
  );

  deletePullRequestLog$ = createEffect(() =>
    this.actions$.pipe(
      ofType(PullRequestActions.deletePullRequestLog),
      mergeMap(({ id }) =>
        this.http.delete(`${this.apiUrl}/pullrequests/${id}`).pipe(
          map(() => PullRequestActions.deletePullRequestLogSuccess({ id })),
          catchError(saveFailed(this.notification, 'Pull Request Not Deleted', PullRequestActions.deletePullRequestLogSuccess))
        )
      )
    )
  );
}
