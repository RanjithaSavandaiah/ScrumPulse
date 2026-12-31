import { Component, inject } from '@angular/core';
import { Router } from '@angular/router';
import { DemoModeService } from './demo-mode.service';

/**
 * Turns demo mode on and opens the application. Replaces itself in the history, so "back" does not start the
 * demo again.
 */
@Component({
  selector: 'app-demo-entry',
  template: `
    <p class="demo-loading" role="status">Loading the ScrumPulse demo…</p>
  `,
  styles: [
    `
      .demo-loading {
        padding: 4rem 1.5rem;
        text-align: center;
        color: var(--text-secondary);
      }
    `
  ]
})
export class DemoEntryComponent {
  constructor() {
    inject(DemoModeService).enable();
    void inject(Router).navigate(['/app'], { replaceUrl: true });
  }
}
