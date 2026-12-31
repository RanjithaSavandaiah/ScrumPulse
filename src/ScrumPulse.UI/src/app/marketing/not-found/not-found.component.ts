import { Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { FooterComponent } from '../../core/components/footer/footer.component';
import { MarketingHeaderComponent } from '../marketing-header.component';
import { PageMetadataService } from '../page-metadata.service';

/** Sent with status 404. */
@Component({
  selector: 'app-not-found',
  imports: [RouterLink, MarketingHeaderComponent, FooterComponent],
  styleUrl: '../marketing.css',
  template: `
    <app-marketing-header />

    <main class="marketing-page">
      <h1>This page does not exist</h1>
      <p>The address may have a typo, or the page has moved. One of these is probably what you were looking for:</p>
      <ul>
        <li><a routerLink="/blog">All articles</a></li>
        <li><a routerLink="/tools">Free calculators</a></li>
        <li><a routerLink="/glossary">Glossary</a></li>
        <li><a routerLink="/">Home page</a></li>
      </ul>
    </main>

    <app-footer />
  `
})
export class NotFoundComponent {
  constructor() {
    inject(PageMetadataService).apply({
      title: 'Page not found - ScrumPulse',
      description: 'This page does not exist. Find articles, calculators and the glossary from here.',
      path: '/not-found',
      hidden: true
    });
  }
}
