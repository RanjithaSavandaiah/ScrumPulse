// Runs after "ng build": adds the ad script, sitemap.xml, robots.txt and ads.txt.
import { cpSync, readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const [output = 'dist/scrum-pulse.ui', webRoot] = process.argv.slice(2);
const site = JSON.parse(readFileSync('src/site.config.json', 'utf8'));
const pages = Object.keys(JSON.parse(readFileSync(join(output, 'prerendered-routes.json'), 'utf8')).routes);
const browser = join(output, 'browser');

// Google only allows ads next to content.
const WITHOUT_ADS = ['/contact', '/privacy-policy', '/terms', '/not-found'];
const account = `<meta name="google-adsense-account" content="${site.adsensePublisherId}">`;
const script = `<script async src="https://pagead2.googlesyndication.com/pagead/js/adsbygoogle.js?client=${site.adsensePublisherId}" crossorigin="anonymous"></script>`;

const entries = [];
for (const page of pages.sort()) {
  const file = join(browser, page, 'index.html');
  const html = readFileSync(file, 'utf8');
  writeFileSync(file, html.replace('</head>', `${account}${WITHOUT_ADS.includes(page) ? '' : script}</head>`));

  if (page === '/not-found') continue;
  const changed = /article:modified_time" content="([\d-]+)"/.exec(html)?.[1];
  entries.push(`  <url><loc>${site.origin}${page}</loc>${changed ? `<lastmod>${changed}</lastmod>` : ''}</url>`);
}

writeFileSync(join(browser, 'sitemap.xml'), `<?xml version="1.0" encoding="UTF-8"?>
<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">
${entries.join('\n')}
</urlset>
`);
writeFileSync(join(browser, 'robots.txt'), `User-agent: *
Allow: /
Disallow: /api/

Sitemap: ${site.origin}/sitemap.xml
`);
writeFileSync(join(browser, 'ads.txt'), `google.com, ${site.adsensePublisherId.replace('ca-', '')}, DIRECT, f08c47fec0942fa0\n`);

if (webRoot) cpSync(browser, webRoot, { recursive: true });
console.log(`${pages.length} pages finished`);
