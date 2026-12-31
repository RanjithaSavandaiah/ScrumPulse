import { Service, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Store } from '@ngrx/store';
import { Observable, tap } from 'rxjs';
import { PullRequestSyncResult } from '../models/scrum.models';
import { PullRequestActions } from '../state';

@Service()
export class PullRequestImportService {
  private readonly http = inject(HttpClient);
  private readonly store = inject(Store);

  sync(): Observable<PullRequestSyncResult> {
    return this.http.post<PullRequestSyncResult>('/api/pullrequests/sync', {}).pipe(tap(() => this.reload()));
  }

  importCsv(file: File): Observable<PullRequestSyncResult> {
    const formData = new FormData();
    formData.append('file', file, file.name);
    return this.http.post<PullRequestSyncResult>('/api/pullrequests/import', formData).pipe(tap(() => this.reload()));
  }

  private reload(): void {
    this.store.dispatch(PullRequestActions.loadPullRequests());
    this.store.dispatch(PullRequestActions.loadDeveloperPrMetrics());
  }
}
