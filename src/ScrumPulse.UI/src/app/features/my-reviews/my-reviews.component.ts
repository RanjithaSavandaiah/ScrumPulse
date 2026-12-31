import { Component, DestroyRef, effect, inject, signal, untracked } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormField, FormRoot, form, maxLength } from '@angular/forms/signals';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ScrumStateService } from '../../core/services/scrum-state.service';
import { MemberSessionService } from '../../core/services/member-session.service';
import { IconComponent } from '../../core/components/icon/icon.component';
import { MonthlyFeedback } from '../../core/models/scrum.models';

/** The 1:1 records of the signed-in member. Not in the store, because the exports read everything in there. */
@Component({
  selector: 'app-my-reviews',
  imports: [FormField, FormRoot, IconComponent, DatePipe],
  templateUrl: './my-reviews.component.html',
  styleUrls: ['../reviews/reviews.component.css', './my-reviews.component.css']
})
export class MyReviewsComponent {
  private readonly state = inject(ScrumStateService);
  private readonly memberSession = inject(MemberSessionService);
  private readonly destroyRef = inject(DestroyRef);

  readonly memberName = signal<string | null>(null);
  readonly records = signal<MonthlyFeedback[]>([]);
  readonly code = signal('');
  readonly codeField = form(this.code, path => maxLength(path, 40));
  readonly error = signal<string | null>(null);
  readonly isBusy = signal(false);

  constructor() {
    effect(() => {
      // Reads the signal, so this runs again after joining another squad.
      this.state.currentTeam();
      untracked(() => this.restoreSignIn());
    });
  }

  signIn(): void {
    const code = this.code().trim();
    if (!code || this.isBusy()) {
      return;
    }

    this.isBusy.set(true);
    this.error.set(null);

    this.memberSession.signInMember(code).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: session => {
        this.isBusy.set(false);
        this.code.set('');
        this.show(session.memberName);
      },
      error: (failure: Error) => {
        this.isBusy.set(false);
        this.error.set(failure.message);
      }
    });
  }

  signOut(): void {
    this.memberSession.signOutMember().pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => this.show(null),
      error: (failure: Error) => this.error.set(failure.message)
    });
  }

  private restoreSignIn(): void {
    this.memberSession.getSession().pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: session => this.show(session.memberName ?? null),
      error: () => this.show(null)
    });
  }

  private show(memberName: string | null): void {
    this.memberName.set(memberName);
    this.records.set([]);

    if (!memberName) {
      return;
    }

    this.memberSession.getMyFeedback().pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: records => this.records.set(records),
      error: (failure: Error) => {
        this.memberName.set(null);
        this.error.set(failure.message);
      }
    });
  }
}
