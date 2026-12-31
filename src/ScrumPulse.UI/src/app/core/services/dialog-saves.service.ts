import { DestroyRef, Signal, inject, signal, Service } from '@angular/core';
import { Actions, ofType } from '@ngrx/effects';
import { ActionCreator } from '@ngrx/store';
import { Subscription, merge } from 'rxjs';
import { filter, map, take } from 'rxjs/operators';
import { SaveActions } from '../state/save-failed';

/** Keeps a dialog open until the change has been saved. */
@Service()
export class DialogSaves {
  private readonly actions$ = inject(Actions);
  private readonly saving = signal(false);
  private waiting?: Subscription;

  readonly inProgress = this.saving.asReadonly();

  /** Closes the dialog when `success` arrives. */
  closeWhenSaved(success: ActionCreator, send: () => void, close: () => void): void {
    if (this.saving()) return;

    this.saving.set(true);
    this.waiting = merge(
      this.actions$.pipe(ofType(success), map(() => true)),
      this.actions$.pipe(ofType(SaveActions.saveFailed), filter(({ expected }) => expected === success.type), map(() => false))
    )
      .pipe(take(1))
      .subscribe(isSaved => {
        this.saving.set(false);
        if (isSaved) close();
      });

    send();
  }

  /** A late answer must not close the next dialog. */
  forget(): void {
    this.waiting?.unsubscribe();
    this.saving.set(false);
  }
}

export function injectSaving(): Signal<boolean> {
  const saves = inject(DialogSaves);
  inject(DestroyRef).onDestroy(() => saves.forget());
  return saves.inProgress;
}
