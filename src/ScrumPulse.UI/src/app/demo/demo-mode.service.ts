import { PLATFORM_ID, inject, signal, Service } from '@angular/core';
import { isPlatformBrowser } from '@angular/common';

/** Demo mode lasts as long as the tab, so it is kept in session storage. */
@Service()
export class DemoModeService {
  private static readonly StorageKey = 'scrumpulse.demoMode';

  private readonly isBrowser = isPlatformBrowser(inject(PLATFORM_ID));
  private readonly active = signal(this.readStoredFlag());

  readonly isActive = this.active.asReadonly();

  enable(): void {
    this.active.set(true);
    this.writeStoredFlag(true);
  }

  disable(): void {
    this.active.set(false);
    this.writeStoredFlag(false);
  }

  private readStoredFlag(): boolean {
    if (!this.isBrowser) {
      return false;
    }

    try {
      return sessionStorage.getItem(DemoModeService.StorageKey) === 'true';
    } catch {
      return false;
    }
  }

  private writeStoredFlag(isActive: boolean): void {
    if (!this.isBrowser) {
      return;
    }

    try {
      if (isActive) {
        sessionStorage.setItem(DemoModeService.StorageKey, 'true');
      } else {
        sessionStorage.removeItem(DemoModeService.StorageKey);
      }
    } catch {
      // Storage is blocked, the demo ends with the next page load.
    }
  }
}
