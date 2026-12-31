import { Component, inject } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { DemoModeService } from '../demo/demo-mode.service';

@Component({
  selector: 'app-marketing-header',
  imports: [RouterLink, RouterLinkActive],
  styleUrl: './marketing.css',
  template: `
    <header class="marketing-header">
      <a routerLink="/" class="brand" aria-label="ScrumPulse home">Scrum<span>Pulse</span></a>

      <nav aria-label="Primary">
        <a routerLink="/blog" routerLinkActive="is-active">Articles</a>
        <a routerLink="/tools" routerLinkActive="is-active">Calculators</a>
        <a routerLink="/glossary" routerLinkActive="is-active">Glossary</a>
        <a routerLink="/about" routerLinkActive="is-active">About</a>
        <a routerLink="/contact" routerLinkActive="is-active">Contact</a>
        <a routerLink="/app" (click)="launchDashboard()" class="btn-launch">Open the app &rarr;</a>
      </nav>
    </header>
  `
})
export class MarketingHeaderComponent {
  private readonly demoMode = inject(DemoModeService);

  /** Ends demo mode. */
  protected launchDashboard(): void {
    this.demoMode.disable();
  }
}
