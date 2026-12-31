import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { tap } from 'rxjs';
import { DEMO_HEADER, DemoModeService } from './demo-mode.service';

const GONE = 410;

/** Sends requests to the sample squads of this tab. Without the header, they would go to the real ones. */
export const demoInterceptor: HttpInterceptorFn = (request, next) => {
  const demoMode = inject(DemoModeService);
  const router = inject(Router);
  const session = demoMode.session();

  if (!session || !request.url.includes('/api/') || request.headers.has(DEMO_HEADER)) return next(request);

  return next(request.clone({ setHeaders: { [DEMO_HEADER]: session.id } })).pipe(
    tap({
      error: (failure: HttpErrorResponse) => {
        // Many requests fail at once, the first one starts the new demo.
        if (failure.status !== GONE || demoMode.session()?.id !== session.id) return;
        demoMode.end();
        void router.navigate(['/demo'], { queryParams: { ended: true } });
      }
    })
  );
};
