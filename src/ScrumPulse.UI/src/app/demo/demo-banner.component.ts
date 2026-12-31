import { Component, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router } from '@angular/router';
import { filter, map } from 'rxjs';
import { DemoModeService } from './demo-mode.service';
import { DemoTourComponent } from './demo-tour.component';

/** Says that the data is made up, on every page of the application. Loaded only in the demo. */
@Component({
  selector: 'app-demo-banner',
  imports: [DemoTourComponent],
  template: `
    @defer (when isShown()) {
      @if (isShown()) { <app-demo-tour /> }
    }
  `
})
export class DemoBannerComponent {
  private readonly demoMode = inject(DemoModeService);
  private readonly router = inject(Router);

  private readonly currentUrl = toSignal(
    this.router.events.pipe(
      filter((event): event is NavigationEnd => event instanceof NavigationEnd),
      map(event => event.urlAfterRedirects)
    ),
    { initialValue: this.router.url }
  );

  protected readonly isShown = computed(() => {
    const path = this.currentUrl().split(/[?#]/)[0];
    return this.demoMode.isActive() && (path.startsWith('/app') || path === '/dashboard');
  });
}
