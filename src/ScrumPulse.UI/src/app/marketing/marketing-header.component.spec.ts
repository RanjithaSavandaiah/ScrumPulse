import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { MarketingHeaderComponent } from './marketing-header.component';
import { DemoModeService } from '../demo/demo-mode.service';
import { DEMO } from '../testing/demo-session.spec';

describe('MarketingHeaderComponent', () => {
  let component: MarketingHeaderComponent;
  let fixture: ComponentFixture<MarketingHeaderComponent>;
  let demoMode: DemoModeService;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [MarketingHeaderComponent],
      providers: [provideRouter([]), provideHttpClientTesting()]
    }).compileComponents();

    demoMode = TestBed.inject(DemoModeService);
    fixture = TestBed.createComponent(MarketingHeaderComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  afterEach(() => {
    demoMode.end();
  });

  it('should create header with navigation links', () => {
    expect(component).toBeTruthy();
    const compiled = fixture.nativeElement as HTMLElement;
    expect(compiled.querySelector('.brand')?.textContent).toContain('ScrumPulse');
    expect(compiled.querySelector('.btn-launch')?.textContent).toContain('Open the app');
  });

  it('should disable demo mode when the app is opened', () => {
    demoMode.open(DEMO);
    expect(demoMode.isActive()).toBeTrue();

    const compiled = fixture.nativeElement as HTMLElement;
    const launchBtn = compiled.querySelector('.btn-launch') as HTMLAnchorElement;
    expect(launchBtn).not.toBeNull();

    launchBtn.click();
    fixture.detectChanges();

    expect(demoMode.isActive()).toBeFalse();
  });
});
