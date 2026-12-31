import { ApplicationConfig, isDevMode } from '@angular/core';
import { provideRouter, withComponentInputBinding, withInMemoryScrolling } from '@angular/router';
import { provideHttpClient, withFetch, withInterceptors } from '@angular/common/http';
import { provideStore } from '@ngrx/store';
import { provideEffects } from '@ngrx/effects';
import { provideStoreDevtools } from '@ngrx/store-devtools';
import { routes } from './app.routes';
import { apiInterceptors } from './core/interceptors/api-interceptors';
import { appEffects, appReducers } from './core/state';

export const appConfig: ApplicationConfig = {
  providers: [
    provideRouter(
      routes,

      // Route parameters become component inputs.
      withComponentInputBinding(),

      // Otherwise a new page opens at the scroll position of the last one.
      withInMemoryScrolling({ scrollPositionRestoration: 'top', anchorScrolling: 'enabled' })
    ),
    provideHttpClient(withFetch(), withInterceptors(apiInterceptors)),
    provideStore(appReducers),
    provideEffects(appEffects),
    // Not in production, the dev tools show all data.
    isDevMode() ? provideStoreDevtools({ maxAge: 25, autoPause: true }) : []
  ]
};
