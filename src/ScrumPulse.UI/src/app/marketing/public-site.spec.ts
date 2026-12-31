import { DOCUMENT, Injector, runInInjectionContext } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { leaveAdsBehind } from '../core/guards/leave-ads-behind.guard';
import { countWords, headingId } from './blog/article';
import { BLOG_POSTS, relatedPosts } from './blog/blog-posts.data';
import { routes as articleRoutes } from './blog/blog-post.routes';
import { GLOSSARY } from './glossary/glossary.data';
import { GlossaryComponent } from './glossary/glossary.component';
import { BlogListComponent } from './blog/blog-list.component';
import { CapacityInput, forecastSprints, parseNumbers, percentile, sprintCapacity } from './tools/calculations';
import { CycleTimePercentilesComponent } from './tools/cycle-time-percentiles.component';
import { SprintCapacityComponent } from './tools/sprint-capacity.component';
import { SprintForecastComponent } from './tools/sprint-forecast.component';
import { TOOLS, ToolsComponent } from './tools/tools.component';

const PAGES = ['/', '/about', '/blog', '/contact', '/glossary', '/tools', ...TOOLS.map(tool => tool.path), ...BLOG_POSTS.map(post => `/blog/${post.slug}`)];

describe('Articles', () => {
  it('have a description that search results can show in full', () => {
    for (const post of BLOG_POSTS) {
      expect(post.summary.length).withContext(post.slug).toBeGreaterThan(80);
      expect(post.summary.length).withContext(post.slug).toBeLessThanOrEqual(160);
    }
    expect(new Set(BLOG_POSTS.flatMap(post => [post.slug, post.title, post.summary])).size).toBe(BLOG_POSTS.length * 3);
  });

  for (const post of BLOG_POSTS) {
    it(`${post.slug} is complete, sourced and has no dead links`, async () => {
      const article = await post.load();
      const html = article.intro + article.sections.map(section => section.html).join('');
      const page = new DOMParser().parseFromString(html, 'text/html');

      const words = countWords(article);
      expect(words).toBeGreaterThan(800);
      expect(Math.abs(words / 220 - post.readingMinutes)).toBeLessThan(1);
      expect(article.sources.length).toBeGreaterThan(0);
      expect(article.sections.length).toBeGreaterThan(5);
      expect(new Set(article.sections.map(section => headingId(section.heading))).size).toBe(article.sections.length);

      for (const link of Array.from(page.querySelectorAll('a'))) expect(PAGES).toContain(link.getAttribute('href')!);
      for (const image of Array.from(page.querySelectorAll('img'))) {
        expect((await fetch(image.getAttribute('src')!)).ok).withContext(image.src).toBeTrue();
        expect(image.alt.length).toBeGreaterThan(40);
      }
    });
  }

  it('suggest three others, on the same topic where possible', () => {
    for (const post of BLOG_POSTS) {
      const related = relatedPosts(post.slug);
      expect(new Set([post, ...related]).size).toBe(4);
      expect(related[0].topic).toBe(post.topic);
    }
  });
});

describe('Public pages', () => {
  const open = async (url: string) => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter(
          [
            { path: 'blog', component: BlogListComponent },
            { path: 'blog/:slug', children: articleRoutes },
            { path: 'glossary', component: GlossaryComponent },
            { path: 'tools', component: ToolsComponent }
          ],
          withComponentInputBinding()
        )
      ]
    });
    const harness = await RouterTestingHarness.create(url);
    return harness.routeNativeElement!;
  };
  const tag = (selector: string) => document.querySelector(selector)?.getAttribute('content');

  it('show an article with its contents, and describe it to search engines', async () => {
    const post = BLOG_POSTS.find(candidate => candidate.updatedOn)!;
    const page = await open(`/blog/${post.slug}`);

    expect(page.querySelector('h1')?.textContent).toBe(post.title);
    for (const link of Array.from(page.querySelectorAll('.article-contents a'))) {
      expect(page.querySelector(`[id="${link.getAttribute('href')!.split('#')[1]}"]`)).not.toBeNull();
    }
    expect(page.querySelector('app-ad-banner ins')).toBeNull();
    expect([tag("meta[property='article:published_time']"), tag("meta[property='article:modified_time']"), tag("meta[name='robots']")]).toEqual([post.publishedOn, post.updatedOn!, 'index, follow, max-image-preview:large']);
  });

  it('say so when an article does not exist, and keep that page out of search results', async () => {
    const page = await open('/blog/no-such-article');

    expect(page.textContent).toContain('This page does not exist');
    expect(tag("meta[name='robots']")).toBe('noindex');
  });

  it('list every article once', async () => {
    const page = await open('/blog');

    expect(Array.from(page.querySelectorAll('.post-card')).map(card => card.getAttribute('href')).sort()).toEqual(BLOG_POSTS.map(post => `/blog/${post.slug}`).sort());
  });

  it('explain terms in alphabetical order, with links that work', async () => {
    const page = await open('/glossary');

    const terms = GLOSSARY.map(entry => entry.term.toLowerCase().replace(/[^a-z ]/g, ''));
    expect(terms).toEqual([...terms].sort());
    expect(page.querySelectorAll('dt').length).toBe(GLOSSARY.length);
    for (const entry of GLOSSARY) if (entry.link) expect(PAGES).toContain(entry.link.path);
  });

  it('offer every calculator', async () => {
    expect((await open('/tools')).querySelectorAll('.post-card').length).toBe(TOOLS.length);
  });
});

describe('Leaving a page with ads', () => {
  const guard = (scriptLoaded: boolean) => {
    const assign = jasmine.createSpy('assign');
    const fake = { querySelector: () => (scriptLoaded ? {} : null), location: { assign } };
    const injector = Injector.create({ providers: [{ provide: DOCUMENT, useValue: fake }] });
    return { result: runInInjectionContext(injector, () => leaveAdsBehind({} as never, { url: '/app?tab=retro' } as never)), assign };
  };

  it('loads the app afresh, so no advertising script runs next to personal data', () => {
    const { result, assign } = guard(true);

    expect(result).toBeFalse();
    expect(assign).toHaveBeenCalledOnceWith('/app?tab=retro');
  });

  it('simply continues when there is no such script', () => {
    const { result, assign } = guard(false);

    expect(result).toBeTrue();
    expect(assign).not.toHaveBeenCalled();
  });
});

describe('Calculations', () => {
  it('read numbers however they were pasted', () => {
    expect(parseNumbers('1, 2;3\n4.5\t6').values).toEqual([1, 2, 3, 4.5, 6]);
    expect(parseNumbers('1 two -3')).toEqual({ values: [1], rejected: ['two', '-3'] });
    expect(parseNumbers('  ')).toEqual({ values: [], rejected: [] });
  });

  it('find percentiles', () => {
    const days = [3, 1, 2, 5, 2, 19, 3, 4, 2, 9, 1, 3, 27, 2, 6, 4, 3, 12, 7, 5];
    expect([0, 0.5, 0.85, 0.95, 1].map(share => percentile(days, share))).toEqual([1, 3, 9, 19, 27]);
  });

  it('forecast the example in the article', () => {
    const { rows, even, likely, safe } = forecastSprints([6, 9, 4, 7, 8, 3, 7, 8], 40)!;
    expect([even, likely, safe]).toEqual([7, 7, 8]);
    expect(rows.filter(row => row.sprints >= 6 && row.sprints <= 8).map(row => row.chance)).toEqual([48, 87, 99]);
    expect(forecastSprints([2, 13, 5, 1, 12, 4, 3, 12], 40)!.likely).toBe(9);
    expect(Math.max(...forecastSprints([5, 5], 10)!.rows.map(row => row.chance))).toBe(99);
  });

  it('do not forecast without work or progress', () => {
    expect([forecastSprints([1], 0), forecastSprints([0, 0], 5), forecastSprints([], 5)]).toEqual([null, null, null]);
  });

  it('work out the example capacity, and never go below zero', () => {
    const team: CapacityInput = { people: 6, days: 10, hoursPerDay: 8, publicHolidays: 1, leaveDays: 6, meetingShare: 15, supportShare: 20 };
    expect(sprintCapacity(team).map(step => step.hours)).toEqual([480, 432, 384, 326, 261]);
    expect(sprintCapacity({ ...team, leaveDays: 500, publicHolidays: 11 }).map(step => step.hours)).toEqual([480, 0, 0, 0, 0]);
  });
});

describe('Calculators', () => {
  const show = <T>(type: new () => T) => {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    const fixture = TestBed.createComponent(type);
    fixture.detectChanges();
    const page = fixture.nativeElement as HTMLElement;
    const field = (id: string) => page.querySelector(`[data-testid="${id}"]`) as HTMLInputElement;
    return {
      read: (id: string) => field(id).textContent!.trim(),
      result: () => page.querySelector('.tool-result')!.textContent!,
      type: async (id: string, value: string) => {
        field(id).value = value;
        field(id).dispatchEvent(new Event('input'));
        fixture.detectChanges();
        await fixture.whenStable();
      }
    };
  };

  it('forecast Sprints and explain what is missing', async () => {
    const page = show(SprintForecastComponent);
    expect(page.read('likely')).toBe('7 Sprints');
    await page.type('items', '80');
    expect(page.read('likely')).not.toBe('7 Sprints');

    await page.type('items', '0');
    expect(page.result()).toContain('between 1 and 500');
    for (const [history, problem] of [['5, six, 7', 'not a number: six'], ['5, 6', 'at least three Sprints'], ['0 0 0', 'finished item']]) {
      await page.type('history', history);
      expect(page.result()).toContain(problem);
    }
  });

  it('show capacity and explain impossible input', async () => {
    const page = show(SprintCapacityComponent);
    expect(page.read('capacity')).toBe('261 hours');
    await page.type('leaveDays', '0');
    expect(page.read('capacity')).toBe('294 hours');
    await page.type('meetingShare', '120');
    expect(page.result()).toContain('between 0 and 100');
    await page.type('meetingShare', '15');
    await page.type('people', '0');
    expect(page.result()).toContain('at least one person');
  });

  it('turn durations into a sentence, with a warning when there are few', async () => {
    const page = show(CycleTimePercentilesComponent);
    expect([page.read('expectation'), page.read('average')]).toEqual(['85% of our items within 9 days', '6']);
    expect(page.result()).toContain('75% took no longer');
    expect(page.result()).not.toContain('fewer than 20');

    await page.type('durations', '1 2 3 4 5');
    expect(page.result()).toContain('fewer than 20');
    await page.type('durations', '1 2');
    expect(page.result()).toContain('at least five');
    await page.type('durations', '1 x');
    expect(page.result()).toContain('not a number: x');
  });
});
