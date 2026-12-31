import { Component, afterNextRender, input } from '@angular/core';
import site from '../../../../site.config.json';

/**
 * An ad inside an article. Empty until an ad unit is set in site.config.json. Never use this in the
 * application, it shows personal data.
 */
@Component({
  selector: 'app-ad-banner',
  styleUrl: './ad-banner.component.css',
  template: `
    @if (slot()) {
      <aside class="ad" aria-label="Advertisements">
        <span class="ad-label">Advertisements</span>
        <ins
          class="adsbygoogle"
          [attr.data-ad-client]="client"
          [attr.data-ad-slot]="slot()"
          data-ad-format="auto"
          data-full-width-responsive="true"
        ></ins>
      </aside>
    }
  `
})
export class AdBannerComponent {
  readonly slot = input(site.adsenseArticleSlot);
  protected readonly client = site.adsensePublisherId;

  constructor() {
    afterNextRender(() => {
      if (!this.slot()) return;

      try {
        const page = window as unknown as { adsbygoogle?: object[] };
        (page.adsbygoogle ??= []).push({});
      } catch {
        // The ad script throws when there is not enough room.
      }
    });
  }
}
