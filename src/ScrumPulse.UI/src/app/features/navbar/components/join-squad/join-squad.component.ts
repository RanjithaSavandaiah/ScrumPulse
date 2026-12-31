import { Component, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { IconComponent } from '../../../../core/components/icon/icon.component';
import { SquadModalComponent } from '../squad-modal/squad-modal.component';

/** Instead of a screen that would be empty, because nobody is signed in. */
@Component({
  selector: 'app-join-squad',
  imports: [RouterLink, IconComponent, SquadModalComponent],
  template: `
    <section class="glass-panel join-panel" data-testid="join-squad">
      <app-icon name="users" [size]="36" color="var(--primary-text)" />
      <h2>Join your squad</h2>
      <p>You are not signed in, or your session has ended. Your Scrum Master has the join code of your squad.</p>
      <div class="join-actions">
        <button type="button" class="btn-primary" (click)="isJoining.set(true)">Enter join code</button>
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
  protected readonly isJoining = signal(false);
}
