import { Component, inject } from '@angular/core';
import { FooterComponent } from '../../core/components/footer/footer.component';
import { MarketingHeaderComponent } from '../../marketing/marketing-header.component';
import { PageMetadataService } from '../../marketing/page-metadata.service';

@Component({
  selector: 'app-privacy-policy',
  imports: [MarketingHeaderComponent, FooterComponent],
  templateUrl: './privacy-policy.component.html',
  styleUrl: '../../marketing/marketing.css'
})
export class PrivacyPolicyComponent {
  constructor() {
    inject(PageMetadataService).apply({
      title: 'Privacy policy - ScrumPulse',
      description: 'What ScrumPulse stores and why, how advertising cookies work on its public pages, who receives data, and how to have yours deleted.',
      path: '/privacy-policy'
    });
  }
}
