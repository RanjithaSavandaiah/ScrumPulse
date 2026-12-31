import { Component, OnInit, inject, input, signal } from '@angular/core';
import { Router } from '@angular/router';
import { DemoModeService } from './demo-mode.service';

/** Starts a new demo and opens the application. Replaces itself in the history, so "back" does not start another one. */
@Component({
  selector: 'app-demo-entry',
  template: `
    <main class="demo-loading">
      @if (hasFailed()) {
        <p role="alert">The demo could not be started. The server may be busy, please try again in a minute.</p>
        <button type="button" class="btn-primary" (click)="start()">Try again</button>
      } @else {
        <p role="status">
          @if (ended()) { The demo was not used for a while, so it starts again. }
          Preparing your own copy of the sample squads…
        </p>
      }
    </main>
  `,
  styles: `
    .demo-loading {
      padding: 4rem 1.5rem;
      text-align: center;
      color: var(--text-secondary);
    }

    .demo-loading .btn-primary {
      margin-top: 1rem;
    }
  `
})
export class DemoEntryComponent implements OnInit {
  private readonly demoMode = inject(DemoModeService);
  private readonly router = inject(Router);

  /** From the address, when the server had deleted the demo before. */
  readonly ended = input<string>();

  protected readonly hasFailed = signal(false);

  ngOnInit(): void {
    this.start();
  }

  protected start(): void {
    this.hasFailed.set(false);
    this.demoMode.start().subscribe({
      next: () => void this.router.navigate(['/app'], { replaceUrl: true }),
      error: () => this.hasFailed.set(true)
    });
  }
}
