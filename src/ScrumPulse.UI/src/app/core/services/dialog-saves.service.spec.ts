import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideEffects } from '@ngrx/effects';
import { Store, provideStore } from '@ngrx/store';
import { apiInterceptors } from '../interceptors/api-interceptors';
import { BlockerActions, appReducers } from '../state';
import { BlockersEffects } from '../state/blockers/blockers.effects';
import { DialogSaves, injectSaving } from './dialog-saves.service';
import { NotificationService } from './notification.service';

@Component({ template: '' })
class DialogComponent {
  readonly isSubmitting = injectSaving();
}

describe('Dialog while its change is being saved', () => {
  let saves: DialogSaves;
  let http: HttpTestingController;
  let error: jasmine.Spy;
  let closed: number;

  const save = () =>
    saves.closeWhenSaved(
      BlockerActions.createBlockerSuccess,
      () => TestBed.inject(Store).dispatch(BlockerActions.createBlocker({ blocker: { title: 'No VPN' } as never })),
      () => closed++
    );

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withInterceptors(apiInterceptors)), provideHttpClientTesting(), provideStore(appReducers), provideEffects(BlockersEffects)]
    });
    saves = TestBed.inject(DialogSaves);
    http = TestBed.inject(HttpTestingController);
    error = spyOn(TestBed.inject(NotificationService), 'showError');
    spyOn(console, 'error');
    closed = 0;
  });

  it('closes when the server has saved it', () => {
    save();
    expect([saves.inProgress(), closed]).toEqual([true, 0]);

    http.expectOne('/api/blockers').flush({ id: 'b1', title: 'No VPN' });

    expect([saves.inProgress(), closed]).toEqual([false, 1]);
  });

  it('stays open when saving fails, and can be tried again', () => {
    save();
    http.expectOne('/api/blockers').flush({ detail: 'Title is taken' }, { status: 400, statusText: 'Bad Request' });

    expect([saves.inProgress(), closed]).toEqual([false, 0]);
    expect(error).toHaveBeenCalledOnceWith('Blocker Not Saved', 'Title is taken', 'alert-triangle');

    save();
    http.expectOne('/api/blockers').flush({ id: 'b1' });
    expect(closed).toBe(1);
  });

  it('is not affected by another change that fails meanwhile', () => {
    save();
    TestBed.inject(Store).dispatch(BlockerActions.deleteBlocker({ id: 'b9' }));
    http.expectOne('/api/blockers/b9').flush(null, { status: 500, statusText: 'Server Error' });

    expect(saves.inProgress()).toBeTrue();
  });

  it('sends one request when Save is clicked twice', () => {
    save();
    save();

    expect(http.match('/api/blockers').length).toBe(1);
  });

  it('does not close the next dialog when it was closed before the answer came', () => {
    const dialog = TestBed.createComponent(DialogComponent);
    save();
    expect(dialog.componentInstance.isSubmitting()).toBeTrue();

    dialog.destroy();
    http.expectOne('/api/blockers').flush({ id: 'b1' });

    expect([saves.inProgress(), closed]).toEqual([false, 0]);
  });
});
