import { inject, Service } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Actions, createEffect, ofType } from '@ngrx/effects';
import { of } from 'rxjs';
import { catchError, map, mergeMap, switchMap } from 'rxjs/operators';
import { TeamMemberActions } from './team-members.actions';
import { TeamMember } from '../../models/scrum.models';
import { NotificationService } from '../../services/notification.service';
import { saveFailed } from '../save-failed';

@Service({ autoProvided: false })
export class TeamMembersEffects {
  private actions$ = inject(Actions);
  private http = inject(HttpClient);
  private notification = inject(NotificationService);
  private apiUrl = '/api';

  loadTeamMembers$ = createEffect(() =>
    this.actions$.pipe(
      ofType(TeamMemberActions.loadTeamMembers),
      switchMap(() =>
        this.http.get<TeamMember[]>(`${this.apiUrl}/teammembers?all=true`).pipe(
          map(members => TeamMemberActions.loadTeamMembersSuccess({ members })),
          catchError(error => of(TeamMemberActions.loadTeamMembersFailure({ error: error.message })))
        )
      )
    )
  );

  createMember$ = createEffect(() =>
    this.actions$.pipe(
      ofType(TeamMemberActions.createTeamMember),
      mergeMap(({ member }) =>
        this.http.post<TeamMember>(`${this.apiUrl}/teammembers`, member).pipe(
          map(created => TeamMemberActions.createTeamMemberSuccess({ member: created })),
          catchError(saveFailed(this.notification, 'Team Member Not Added', TeamMemberActions.createTeamMemberSuccess))
        )
      )
    )
  );

  updateMember$ = createEffect(() =>
    this.actions$.pipe(
      ofType(TeamMemberActions.updateTeamMember),
      mergeMap(({ member }) =>
        this.http.put<TeamMember>(`${this.apiUrl}/teammembers/${member.id}`, member).pipe(
          map(updated => TeamMemberActions.updateTeamMemberSuccess({ member: updated })),
          catchError(saveFailed(this.notification, 'Team Member Not Saved', TeamMemberActions.updateTeamMemberSuccess))
        )
      )
    )
  );

  deleteMember$ = createEffect(() =>
    this.actions$.pipe(
      ofType(TeamMemberActions.deleteTeamMember),
      mergeMap(({ id }) =>
        this.http.delete(`${this.apiUrl}/teammembers/${id}`).pipe(
          map(() => TeamMemberActions.deleteTeamMemberSuccess({ id })),
          catchError(saveFailed(this.notification, 'Team Member Not Removed', TeamMemberActions.deleteTeamMemberSuccess))
        )
      )
    )
  );
}
