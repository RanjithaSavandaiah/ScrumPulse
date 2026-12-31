import { HttpInterceptorFn, HttpErrorResponse } from '@angular/common/http';
import { catchError, throwError } from 'rxjs';

/** A failed request with a message for the user. */
export class ApiError extends Error {
  constructor(message: string, readonly status: number, readonly error: unknown) {
    super(message);
    this.name = 'ApiError';
  }
}

export const errorInterceptor: HttpInterceptorFn = (request, next) =>
  next(request).pipe(
    catchError((failure: HttpErrorResponse) => {
      const message = describe(failure);
      console.error(`[ScrumPulse HTTP Error] [${request.method} ${request.url}]:`, message, failure);

      return throwError(() => new ApiError(message, failure.status, failure.error));
    })
  );

function describe(failure: HttpErrorResponse): string {
  const body = failure.error;

  if (body instanceof ErrorEvent) {
    return `Client Error: ${body.message}`;
  }

  // The title only says that there were validation errors.
  const fieldErrors = body?.errors ? Object.values(body.errors).flat().join(', ') : '';
  const explanation = body?.message || body?.detail || body?.error || fieldErrors || body?.title;

  if (explanation) {
    return explanation;
  }

  if (failure.status === 401 && !failure.url?.includes('/api/auth/')) {
    return 'You are not signed in any more. Reload the page and join your squad again.';
  }

  return failure.status === 0
    ? 'The server cannot be reached. Please check your connection.'
    : `HTTP ${failure.status}: ${failure.statusText}`;
}
