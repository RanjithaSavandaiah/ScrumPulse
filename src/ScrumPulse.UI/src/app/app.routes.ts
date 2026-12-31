import { Routes } from '@angular/router';
import { leaveAdsBehind } from './core/guards/leave-ads-behind.guard';

/** /dashboard is the old address of /app. */
export const routes: Routes = [
  {
    path: '',
    pathMatch: 'full',
    loadComponent: () => import('./marketing/landing/landing.component').then((module) => module.LandingComponent)
  },
  {
    path: 'about',
    loadComponent: () => import('./marketing/about/about.component').then((module) => module.AboutComponent)
  },
  {
    path: 'contact',
    loadComponent: () => import('./marketing/contact/contact.component').then((module) => module.ContactComponent)
  },
  {
    path: 'blog',
    loadComponent: () => import('./marketing/blog/blog-list.component').then((module) => module.BlogListComponent)
  },
  {
    path: 'blog/:slug',
    loadChildren: () => import('./marketing/blog/blog-post.routes').then((module) => module.routes)
  },
  {
    path: 'tools',
    loadComponent: () => import('./marketing/tools/tools.component').then((module) => module.ToolsComponent)
  },
  {
    path: 'tools/sprint-forecast',
    loadComponent: () => import('./marketing/tools/sprint-forecast.component').then((module) => module.SprintForecastComponent)
  },
  {
    path: 'tools/sprint-capacity',
    loadComponent: () => import('./marketing/tools/sprint-capacity.component').then((module) => module.SprintCapacityComponent)
  },
  {
    path: 'tools/cycle-time-percentiles',
    loadComponent: () => import('./marketing/tools/cycle-time-percentiles.component').then((module) => module.CycleTimePercentilesComponent)
  },
  {
    path: 'glossary',
    loadComponent: () => import('./marketing/glossary/glossary.component').then((module) => module.GlossaryComponent)
  },

  {
    path: 'privacy-policy',
    loadComponent: () =>
      import('./legal/privacy-policy/privacy-policy.component').then((module) => module.PrivacyPolicyComponent)
  },
  { path: 'privacy', redirectTo: 'privacy-policy', pathMatch: 'full' },
  {
    path: 'terms',
    loadComponent: () => import('./legal/terms/terms.component').then((module) => module.TermsComponent)
  },
  { path: 'terms-of-service', redirectTo: 'terms', pathMatch: 'full' },

  {
    path: 'demo',
    canActivate: [leaveAdsBehind],
    loadComponent: () => import('./demo/demo-entry.component').then((module) => module.DemoEntryComponent)
  },

  // Before 'app', which matches everything below it.
  {
    path: 'app/board-connection',
    canActivate: [leaveAdsBehind],
    loadComponent: () =>
      import('./features/board-connection/board-connection.component').then(
        (module) => module.BoardConnectionComponent
      )
  },
  {
    path: 'app',
    canActivate: [leaveAdsBehind],
    loadComponent: () => import('./features/dashboard/dashboard.component').then((module) => module.DashboardComponent)
  },

  { path: 'dashboard', redirectTo: 'app', pathMatch: 'full' },

  {
    path: 'not-found',
    loadComponent: () => import('./marketing/not-found/not-found.component').then((module) => module.NotFoundComponent)
  },
  {
    path: '**',
    loadComponent: () => import('./marketing/not-found/not-found.component').then((module) => module.NotFoundComponent)
  }
];
