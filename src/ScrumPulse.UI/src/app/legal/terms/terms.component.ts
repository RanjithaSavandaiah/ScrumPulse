import { Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { FooterComponent } from '../../core/components/footer/footer.component';
import { MarketingHeaderComponent } from '../../marketing/marketing-header.component';
import { PageMetadataService } from '../../marketing/page-metadata.service';

@Component({
  selector: 'app-terms',
  imports: [RouterLink, MarketingHeaderComponent, FooterComponent],
  templateUrl: './terms.component.html',
  styleUrl: '../../marketing/marketing.css'
})
export class TermsComponent {
  constructor() {
    inject(PageMetadataService).apply({
      title: 'Terms of use - ScrumPulse',
      description: 'The terms for the ScrumPulse website, articles, calculators and app, in plain English.',
      path: '/terms'
    });
  }
}
