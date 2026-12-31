import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { PrivacyPolicyComponent } from './privacy-policy.component';

describe('PrivacyPolicyComponent', () => {
  it('covers what the site has to say about data', () => {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    const fixture = TestBed.createComponent(PrivacyPolicyComponent);
    fixture.detectChanges();
    const text = (fixture.nativeElement as HTMLElement).textContent!;

    // The first three are wording Google requires from every site that shows its ads.
    for (const topic of ['use cookies to serve ads based on your prior visits', 'enables it and its partners to serve ads', 'opt out of personalised advertising', 'Groq', 'How long data is kept', 'Your rights']) {
      expect(text).toContain(topic);
    }
    expect(document.title).toContain('Privacy policy');
  });
});
