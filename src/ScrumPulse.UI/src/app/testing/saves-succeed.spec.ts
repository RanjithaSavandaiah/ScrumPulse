import { TestBed } from '@angular/core/testing';
import { DialogSaves } from '../core/services/dialog-saves.service';

/** For screens tested without a server: every save succeeds at once. */
export const savesSucceed = () =>
  spyOn(TestBed.inject(DialogSaves), 'closeWhenSaved').and.callFake((_success, send, close) => {
    send();
    close();
  });
