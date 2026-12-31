import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TermsComponent } from './terms.component';

describe('TermsComponent', () => {
  it('covers use, advertising and liability', () => {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    const fixture = TestBed.createComponent(TermsComponent);
    fixture.detectChanges();
    const text = (fixture.nativeElement as HTMLElement).textContent!;

    for (const topic of ['Using the app', 'Advertisements', 'liability']) expect(text).toContain(topic);
    expect(document.title).toContain('Terms of use');
  });
});
