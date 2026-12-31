import { Service, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, tap } from 'rxjs';
import { MonthlyFeedback, SessionState } from '../models/scrum.models';

@Service()
export class MemberSessionService {
  private readonly http = inject(HttpClient);

  /** Who signed in with a personal code, as far as the last answer said. */
  readonly memberName = signal<string | null>(null);

  getSession(): Observable<SessionState> {
    return this.http.get<SessionState>('/api/auth/session').pipe(tap(session => this.memberName.set(session?.memberName ?? null)));
  }

  signInMember(code: string): Observable<SessionState> {
    return this.http.post<SessionState>('/api/auth/member', { code }).pipe(tap(session => this.memberName.set(session?.memberName ?? null)));
  }

  signOutMember(): Observable<void> {
    return this.http.delete<void>('/api/auth/member').pipe(tap(() => this.memberName.set(null)));
  }

  getMyFeedback(): Observable<MonthlyFeedback[]> {
    return this.http.get<MonthlyFeedback[]>('/api/my/feedback');
  }

  issueSignInCode(memberId: string): Observable<{ code: string }> {
    return this.http.post<{ code: string }>(`/api/teammembers/${memberId}/sign-in-code`, {});
  }
}
