import { Component, computed, effect, inject, input } from '@angular/core';
import { DatePipe } from '@angular/common';
import { ResolveFn, RouterLink } from '@angular/router';
import { AdBannerComponent } from '../../core/components/ad-banner/ad-banner.component';
import { FooterComponent } from '../../core/components/footer/footer.component';
import { MarketingHeaderComponent } from '../marketing-header.component';
import { NotFoundComponent } from '../not-found/not-found.component';
import { PageMetadataService } from '../page-metadata.service';
import { Article } from './article';
import { ArticleContentComponent } from './article-content.component';
import { findPostBySlug, relatedPosts } from './blog-posts.data';

/** Loaded before the page opens, so the text is prerendered. */
export const articleResolver: ResolveFn<Article | null> = route => findPostBySlug(route.paramMap.get('slug') ?? '')?.load() ?? null;

@Component({
  selector: 'app-blog-post',
  imports: [RouterLink, DatePipe, MarketingHeaderComponent, FooterComponent, ArticleContentComponent, AdBannerComponent, NotFoundComponent],
  styleUrl: '../marketing.css',
  template: `
    @if (post(); as post) {
      <app-marketing-header />

      <main class="marketing-page">
        <a class="back-link" routerLink="/blog">← All articles</a>

        <article>
          <header class="article-header">
            <h1>{{ post.title }}</h1>
            <div class="post-meta">
              <span class="topic-tag">{{ post.topic }}</span>
              <span>By <a routerLink="/about">Ranjitha Savandaiah</a></span>
              <time [attr.datetime]="post.updatedOn ?? post.publishedOn">
                {{ post.updatedOn ? 'Updated' : 'Published' }} {{ post.updatedOn ?? post.publishedOn | date: 'd MMMM yyyy' }}
              </time>
              <span>{{ post.readingMinutes }} min read</span>
            </div>
          </header>

          @if (article(); as content) {
            <app-article-content [article]="content" [path]="'/blog/' + post.slug" />
          }
        </article>

        <app-ad-banner />

        <section class="author-box">
          <h2>About the author</h2>
          <p>
            Ranjitha Savandaiah is a software engineer with more than eleven years of experience in .NET and Angular. She builds
            <a routerLink="/about">ScrumPulse</a>, a free tool that shows teams where their time goes. Corrections and other opinions are
            welcome: <a routerLink="/contact">get in touch</a>.
          </p>
        </section>

        <section>
          <h2>Read next</h2>
          <div class="post-list">
            @for (next of related(); track next.slug) {
              <a class="post-card" [routerLink]="['/blog', next.slug]">
                <h3>{{ next.title }}</h3>
                <p>{{ next.summary }}</p>
              </a>
            }
          </div>
        </section>
      </main>

      <app-footer />
    } @else {
      <app-not-found />
    }
  `
})
export class BlogPostComponent {
  /** Set by the router. */
  readonly slug = input<string>('');
  readonly article = input<Article | null>(null);

  protected readonly post = computed(() => findPostBySlug(this.slug()));
  protected readonly related = computed(() => relatedPosts(this.slug()));

  constructor() {
    const metadata = inject(PageMetadataService);

    effect(() => {
      const post = this.post();
      if (!post) return;

      metadata.apply({
        title: `${post.title} - ScrumPulse`,
        description: post.summary,
        path: `/blog/${post.slug}`,
        publishedOn: post.publishedOn,
        updatedOn: post.updatedOn
      });
    });
  }
}
