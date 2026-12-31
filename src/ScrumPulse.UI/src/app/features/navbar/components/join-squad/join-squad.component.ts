import { Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { IconComponent } from '../../../../core/components/icon/icon.component';
import { ScrumStateService } from '../../../../core/services/scrum-state.service';
import { readSquadId } from '../../../../core/utils/remembered-choices';
import { SquadModalComponent } from '../squad-modal/squad-modal.component';

/** Why the server sent the browser back without a session. */
const SIGN_IN_PROBLEMS: Record<string, string> = {
  'failed': 'The sign-in with your company account did not work. Try again, or use the join code.',
  'not-on-roster': 'You are signed in at your company, but no squad has your work email on its roster, or one has it twice. Ask your Scrum Master to correct it on the team roster.'
};

/** Instead of a screen that would be empty, because nobody is signed in. */
@Component({
  selector: 'app-join-squad',
  imports: [RouterLink, IconComponent, SquadModalComponent],
  template: `
    <section class="glass-panel join-panel" data-testid="join-squad">
      <app-icon name="users" [size]="36" color="var(--primary-text)" />
      <h2>Join your squad</h2>
      <p>You are not signed in, or your session has ended. Your Scrum Master has the join code of your squad.</p>
      @if (problem) {
        <p class="problem" role="alert">{{ problem }}</p>
      }
      <div class="join-actions">
        @if (companySignInName(); as name) {
          <a class="btn-primary" [href]="companySignIn()">Sign in with your {{ name }}</a>
        }
        <button type="button" [class]="companySignInName() ? 'btn-secondary' : 'btn-primary'" (click)="isJoining.set(true)">Enter join code</button>
        <a class="btn-secondary" routerLink="/demo">Try the demo</a>
      </div>
    </section>

    @if (isJoining()) {
      <app-squad-modal initialTab="join" (closed)="isJoining.set(false)" />
    }
  `,
  styles: `
    .join-panel {
      display: grid;
      justify-items: center;
      gap: 0.75rem;
      padding: 3.5rem 1.5rem;
      text-align: center;
    }

    .join-panel h2,
    .join-panel p {
      margin: 0;
    }

    .join-panel p {
      max-width: 32rem;
      color: var(--text-secondary);
      line-height: 1.5;
    }

    .join-panel .problem {
      color: var(--danger-text);
    }

    .join-actions {
      display: flex;
      flex-wrap: wrap;
      justify-content: center;
      gap: 0.75rem;
      margin-top: 0.75rem;
    }

    .join-actions a {
      text-decoration: none;
    }
  `
})
export class JoinSquadComponent {
  protected readonly companySignInName = inject(ScrumStateService).companySignInName;
  /** Leaves the app, so it is a link and not a route. */
  protected readonly companySignIn = computed(() => {
    const squadId = readSquadId();
    return squadId ? `/api/auth/sso?team=${encodeURIComponent(squadId)}` : '/api/auth/sso';
  });
  protected readonly problem = SIGN_IN_PROBLEMS[inject(ActivatedRoute).snapshot.queryParams['signIn'] ?? ''];
  protected readonly isJoining = signal(false);
}
