import { HttpInterceptorFn } from '@angular/common/http';

/** Sends the session cookie. Needed in development, where the API has another port. Only for our own API. */
export const sessionCredentialsInterceptor: HttpInterceptorFn = (request, next) => {
  const isApiRequest = request.url.startsWith('/api/') || request.url.includes('/api/');

  if (!isApiRequest) {
    return next(request);
  }

  return next(request.clone({ withCredentials: true }));
};
