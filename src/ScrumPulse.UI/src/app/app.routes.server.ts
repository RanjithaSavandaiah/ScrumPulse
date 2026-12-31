import { RenderMode, ServerRoute } from '@angular/ssr';
import { BLOG_POSTS } from './marketing/blog/blog-posts.data';

const PUBLIC_PAGES = [
  '', 'about', 'contact', 'blog', 'tools', 'tools/sprint-forecast', 'tools/sprint-capacity', 'tools/cycle-time-percentiles',
  'glossary', 'privacy-policy', 'terms', 'not-found'
];

/** Public pages are prerendered, the application is not. */
export const serverRoutes: ServerRoute[] = [
  ...PUBLIC_PAGES.map((path): ServerRoute => ({ path, renderMode: RenderMode.Prerender })),
  {
    path: 'blog/:slug',
    renderMode: RenderMode.Prerender,
    getPrerenderParams: async () => BLOG_POSTS.map(({ slug }) => ({ slug }))
  },
  { path: '**', renderMode: RenderMode.Client }
];
