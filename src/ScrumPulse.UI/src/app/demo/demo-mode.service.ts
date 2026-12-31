import { isPlatformBrowser } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { PLATFORM_ID, Service, computed, inject, signal } from '@angular/core';
import { Observable, catchError, of, tap } from 'rxjs';
import { DEMO_KEY } from '../core/utils/choice-storage';

export interface DemoSession {
  /** Opens the copy of the sample squads the server made for this tab. */
  id: string;
  pin: string;
  personalCode: string;
}

export const DEMO_HEADER = 'X-Demo';

/** The demo lasts as long as the tab, so it is kept in session storage. A new tab starts a new one. */
@Service()
export class DemoModeService {
  private readonly http = inject(HttpClient);
  private readonly isBrowser = isPlatformBrowser(inject(PLATFORM_ID));
  private readonly current = signal(this.read());

  readonly session = this.current.asReadonly();
  readonly isActive = computed(() => this.current() !== null);

  /** Replaces the demo of this tab, if there is one, with a fresh one. */
  start(): Observable<DemoSession> {
    this.end();
    return this.http.post<DemoSession>('/api/demo', {}).pipe(tap(session => this.open(session)));
  }

  open(session: DemoSession): void {
    this.current.set(session);
    this.store(storage => storage.setItem(DEMO_KEY, JSON.stringify(session)));
  }

  end(): void {
    const session = this.current();
    if (!session) return;

    this.current.set(null);
    // With everything that was chosen in the demo.
    this.store(storage => Object.keys(storage).filter(key => key.startsWith('scrumpulse')).forEach(key => storage.removeItem(key)));
    // If this fails, the server deletes it later by itself.
    this.http.delete('/api/demo', { headers: { [DEMO_HEADER]: session.id } }).pipe(catchError(() => of(null))).subscribe();
  }

  private read(): DemoSession | null {
    if (!this.isBrowser) return null;

    try {
      return JSON.parse(sessionStorage.getItem(DEMO_KEY) ?? 'null') as DemoSession | null;
    } catch {
      return null;
    }
  }

  private store(change: (storage: Storage) => void): void {
    if (!this.isBrowser) return;

    try {
      change(sessionStorage);
    } catch {
      // Storage is blocked, the demo ends with the next page load.
    }
  }
}
