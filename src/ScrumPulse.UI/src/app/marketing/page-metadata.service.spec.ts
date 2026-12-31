import { PLATFORM_ID } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { PageMetadata, PageMetadataService } from './page-metadata.service';

describe('PageMetadataService', () => {
  const ARTICLE: PageMetadata = { title: 'Small steps - ScrumPulse', description: 'Why small steps are faster.', path: '/blog/small-steps', publishedOn: '2026-01-05' };
  const PAGE: PageMetadata = { title: 'About', description: 'Who writes this.', path: '/about' };

  const structuredData = () => document.getElementById('structured-data')?.textContent;
  const apply = (metadata: PageMetadata, platform: 'server' | 'browser') => {
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({ providers: [{ provide: PLATFORM_ID, useValue: platform }] });
    TestBed.inject(PageMetadataService).apply(metadata);
  };

  afterEach(() => document.getElementById('structured-data')?.remove());

  it('describes an article and a page to search engines while prerendering', () => {
    apply(ARTICLE, 'server');
    const article = JSON.parse(structuredData()!);
    expect([article['@type'], article.headline, article.datePublished, article.dateModified]).toEqual(['Article', 'Small steps', '2026-01-05', '2026-01-05']);

    apply(PAGE, 'server');
    expect(JSON.parse(structuredData()!)['@type']).toBe('WebPage');

    apply({ ...PAGE, hidden: true }, 'server');
    expect(structuredData()).toBeUndefined();
  });

  it('keeps the description of the prerendered page in the browser, and removes it on the next page', () => {
    apply(PAGE, 'server');
    const prerendered = structuredData();

    apply(PAGE, 'browser');
    expect(structuredData()).toBe(prerendered);

    apply(ARTICLE, 'browser');
    expect(structuredData()).toBeUndefined();
  });
});
