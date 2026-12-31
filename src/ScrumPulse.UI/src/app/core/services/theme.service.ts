import { PLATFORM_ID, computed, inject, signal, Service } from '@angular/core';
import { isPlatformBrowser } from '@angular/common';

export type ThemeName = 'dark' | 'light';

@Service()
export class ThemeService {
  private static readonly StorageKey = 'scrumpulse.theme';

  private readonly isBrowser = isPlatformBrowser(inject(PLATFORM_ID));

  private readonly activeTheme = signal<ThemeName>(this.resolveInitialTheme());

  readonly theme = this.activeTheme.asReadonly();
  readonly isDark = computed(() => this.activeTheme() === 'dark');

  constructor() {
    this.applyToDocument(this.activeTheme());
  }

  toggle(): void {
    this.setTheme(this.isDark() ? 'light' : 'dark');
  }

  setTheme(theme: ThemeName): void {
    this.activeTheme.set(theme);
    this.applyToDocument(theme);

    if (!this.isBrowser) {
      return;
    }

    try {
      localStorage.setItem(ThemeService.StorageKey, theme);
    } catch {
      // Storage is blocked, the theme still works.
    }
  }

  /** Stored choice, then the setting of the system, then the default. */
  private resolveInitialTheme(): ThemeName {
    if (!this.isBrowser) {
      return 'dark';
    }

    try {
      const stored = localStorage.getItem(ThemeService.StorageKey);

      if (stored === 'dark' || stored === 'light') {
        return stored;
      }
    } catch {
      // Storage is blocked.
    }

    const prefersLight =
      typeof window !== 'undefined' && window.matchMedia?.('(prefers-color-scheme: light)').matches;

    return prefersLight ? 'light' : 'dark';
  }

  private applyToDocument(theme: ThemeName): void {
    if (!this.isBrowser) {
      return;
    }

    document.documentElement.setAttribute('data-theme', theme);
  }
}
