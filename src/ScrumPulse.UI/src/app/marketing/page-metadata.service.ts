import { isPlatformBrowser } from '@angular/common';
import { DOCUMENT, PLATFORM_ID, inject, Service } from '@angular/core';
import { Meta, Title } from '@angular/platform-browser';
import site from '../../site.config.json';

export interface PageMetadata {
  title: string;

  /** 160 characters at most, search results cut off the rest. */
  description: string;

  path: string;

  /** Only for articles. */
  publishedOn?: string;
  updatedOn?: string;

  hidden?: boolean;
}

const AUTHOR = { '@type': 'Person', name: 'Ranjitha Savandaiah', url: 'https://www.linkedin.com/in/ranjitha-savandaiah' };

@Service()
export class PageMetadataService {
  private readonly title = inject(Title);
  private readonly meta = inject(Meta);

  /** There is no document while prerendering. */
  private readonly document = inject(DOCUMENT);
  private readonly isBrowser = isPlatformBrowser(inject(PLATFORM_ID));

  apply(metadata: PageMetadata): void {
    const address = `${site.origin}${metadata.path}`;

    this.title.setTitle(metadata.title);
    this.meta.updateTag({ name: 'description', content: metadata.description });
    this.meta.updateTag({ name: 'robots', content: metadata.hidden ? 'noindex' : 'index, follow, max-image-preview:large' });

    this.meta.updateTag({ property: 'og:title', content: metadata.title });
    this.meta.updateTag({ property: 'og:description', content: metadata.description });
    this.meta.updateTag({ property: 'og:url', content: address });
    this.meta.updateTag({ property: 'og:type', content: metadata.publishedOn ? 'article' : 'website' });
    this.meta.updateTag({ name: 'twitter:card', content: 'summary' });

    this.setOrRemove('article:published_time', metadata.publishedOn);
    this.setOrRemove('article:modified_time', metadata.publishedOn && (metadata.updatedOn ?? metadata.publishedOn));

    this.setCanonicalUrl(address);
    this.setStructuredData(metadata, address);
  }

  private setOrRemove(property: string, content: string | undefined): void {
    if (content) this.meta.updateTag({ property, content });
    else this.meta.removeTag(`property='${property}'`);
  }

  // A page must have only one canonical address.
  private setCanonicalUrl(url: string): void {
    let canonical = this.document.querySelector<HTMLLinkElement>("link[rel='canonical']");

    if (!canonical) {
      canonical = this.document.createElement('link');
      canonical.setAttribute('rel', 'canonical');
      this.document.head.appendChild(canonical);
    }

    canonical.setAttribute('href', url);
  }

  /**
   * For search engines, which read the prerendered page. The browser only removes what belongs to the page before,
   * because trusted types do not let it write a script.
   */
  private setStructuredData(metadata: PageMetadata, address: string): void {
    const existing = this.document.getElementById('structured-data');
    if (this.isBrowser) {
      if (!existing?.textContent?.includes(`"url":"${address}"`)) existing?.remove();
      return;
    }

    existing?.remove();
    if (metadata.hidden) return;

    const data = metadata.publishedOn
      ? {
          '@type': 'Article',
          headline: metadata.title.replace(/ - ScrumPulse$/, ''),
          datePublished: metadata.publishedOn,
          dateModified: metadata.updatedOn ?? metadata.publishedOn,
          author: AUTHOR,
          publisher: { '@type': 'Organization', name: 'ScrumPulse', url: site.origin }
        }
      : { '@type': 'WebPage', name: metadata.title };

    const script = this.document.createElement('script');
    script.id = 'structured-data';
    script.type = 'application/ld+json';
    script.textContent = JSON.stringify({ '@context': 'https://schema.org', ...data, description: metadata.description, url: address });
    this.document.head.appendChild(script);
  }
}
