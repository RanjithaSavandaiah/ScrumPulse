import { TestBed } from '@angular/core/testing';
import { AdBannerComponent } from './ad-banner.component';

describe('AdBannerComponent', () => {
  const page = window as unknown as { adsbygoogle?: { push: (advert: object) => void } };
  afterEach(() => delete page.adsbygoogle);

  const render = (slot: string) => {
    const fixture = TestBed.createComponent(AdBannerComponent);
    fixture.componentRef.setInput('slot', slot);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  };

  it('shows nothing until there is an ad unit', () => {
    expect(render('').textContent).toBe('');
    expect(page.adsbygoogle).toBeUndefined();
  });

  it('requests one ad and labels it the way Google asks for', () => {
    const element = render('1234567890');

    expect(element.querySelector('.ad-label')?.textContent).toBe('Advertisements');
    expect(element.querySelector('ins')?.getAttribute('data-ad-slot')).toBe('1234567890');
    expect(page.adsbygoogle as unknown).toEqual([{}]);
  });

  it('leaves the article alone when the ad cannot be shown', () => {
    page.adsbygoogle = { push: () => { throw new Error('No slot size for availableWidth=0'); } };

    expect(() => render('1234567890')).not.toThrow();
  });
});
