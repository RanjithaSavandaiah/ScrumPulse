import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AppComponent } from './app.component';

describe('AppComponent', () => {
  let component: AppComponent;
  let fixture: ComponentFixture<AppComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [AppComponent],
      providers: [provideRouter([])]
    }).compileComponents();

    fixture = TestBed.createComponent(AppComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('should create the root AppComponent', () => {
    expect(component).toBeTruthy();
  });

  it('applies the chosen theme on pages without a theme button', () => {
    localStorage.setItem('scrumpulse.theme', 'light');
    document.documentElement.dataset['theme'] = 'dark';
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    TestBed.createComponent(AppComponent);

    expect(document.documentElement.dataset['theme']).toBe('light');
    localStorage.removeItem('scrumpulse.theme');
  });

  it('should contain a router outlet for SPA view rendering', () => {
    const compiled = fixture.nativeElement as HTMLElement;
    expect(compiled.querySelector('router-outlet')).toBeTruthy();
  });

  it('should contain app-confirmation-popup for global action confirmations', () => {
    const compiled = fixture.nativeElement as HTMLElement;
    expect(compiled.querySelector('app-confirmation-popup')).toBeTruthy();
  });
});
