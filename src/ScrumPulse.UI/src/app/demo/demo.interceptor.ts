import { HttpErrorResponse, HttpInterceptorFn, HttpResponse } from '@angular/common/http';
import { inject } from '@angular/core';
import { Observable, delay, of, throwError } from 'rxjs';
import { DemoModeService } from './demo-mode.service';
import { DEMO_BLOCKERS, DEMO_MEMBERS, DEMO_OVERVIEW, DEMO_SPRINTS, DEMO_STANDUPS, DEMO_WORK_ITEMS } from './demo-fixtures';

/** Answers requests with sample data in demo mode. Writing is refused, because it would be lost on reload. */

const SIMULATED_LATENCY_MS = 180;

/** Part of the address, and what to answer. */
const FIXTURE_ROUTES: ReadonlyArray<{ fragment: string; payload: unknown }> = [
  { fragment: '/api/leaves/capacity', payload: null },
  { fragment: '/api/overview', payload: DEMO_OVERVIEW },
  { fragment: '/api/teammembers', payload: DEMO_MEMBERS },
  { fragment: '/api/sprints', payload: DEMO_SPRINTS },
  { fragment: '/api/workitems', payload: DEMO_WORK_ITEMS },
  { fragment: '/api/blockers', payload: DEMO_BLOCKERS },
  { fragment: '/api/standups', payload: DEMO_STANDUPS }
];

export const demoInterceptor: HttpInterceptorFn = (request, next) => {
  const demoMode = inject(DemoModeService);

  if (!demoMode.isActive() || !request.url.includes('/api/')) {
    return next(request);
  }

  if (request.method !== 'GET') {
    return refuseWrite();
  }

  const route = FIXTURE_ROUTES.find((candidate) =>
    request.url.toLowerCase().includes(candidate.fragment)
  );

  // Never fall through to the real API.
  const payload = route ? route.payload : [];

  return of(new HttpResponse({ status: 200, body: payload })).pipe(delay(SIMULATED_LATENCY_MS));
};

function refuseWrite(): Observable<never> {
  return throwError(
    () =>
      new HttpErrorResponse({
        status: 403,
        statusText: 'Demo mode',
        error: {
          title: 'Read-only demo',
          detail:
            'This is a demonstration with sample data, so changes are not saved. Join a squad to use ScrumPulse with your own team.'
        }
      })
  ).pipe(delay(SIMULATED_LATENCY_MS));
}
