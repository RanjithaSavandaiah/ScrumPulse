import { Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { FooterComponent } from '../../core/components/footer/footer.component';
import { MarketingHeaderComponent } from '../marketing-header.component';
import { PageMetadataService } from '../page-metadata.service';
import { Topic } from './article';
import { BLOG_POSTS } from './blog-posts.data';

const TOPICS: { name: Topic; text: string }[] = [
  { name: 'Flow and queues', text: 'Why work waits, and what makes it wait less.' },
  { name: 'Forecasting', text: 'Dates, capacity and estimates that survive contact with reality.' },
  { name: 'Metrics', text: 'Which numbers help, how to read them, and how they go wrong.' },
  { name: 'Scrum practice', text: 'Goals, stand-ups, definitions and retrospectives that earn their time.' },
  { name: 'Code and quality', text: 'Reviews and technical debt, with evidence instead of opinions.' },
  { name: 'Tools and data', text: 'Getting numbers out of your tools, and using AI on them safely.' }
];

@Component({
  selector: 'app-blog-list',
  imports: [RouterLink, MarketingHeaderComponent, FooterComponent],
  styleUrl: '../marketing.css',
  template: `
    <app-marketing-header />

    <main class="marketing-page">
      <h1>Delivery notes</h1>
      <p>
        {{ count }} articles for people who work in or with Scrum teams. Each one explains one idea, shows it with an example you can check, names
        its sources and ends with something you can try this week.
      </p>

      @for (topic of topics; track topic.name) {
        <section>
          <h2>{{ topic.name }}</h2>
          <p>{{ topic.text }}</p>

          <div class="post-list">
            @for (post of topic.posts; track post.slug) {
              <a class="post-card" [routerLink]="['/blog', post.slug]">
                <h3>{{ post.title }}</h3>
                <p>{{ post.summary }}</p>
                <div class="post-meta"><span>{{ post.readingMinutes }} min read</span></div>
              </a>
            }
          </div>
        </section>
      }
    </main>

    <app-footer />
  `
})
export class BlogListComponent {
  protected readonly count = BLOG_POSTS.length;
  protected readonly topics = TOPICS.map(topic => ({ ...topic, posts: BLOG_POSTS.filter(post => post.topic === topic.name) }));

  constructor() {
    inject(PageMetadataService).apply({
      title: 'Articles on Scrum, flow and delivery metrics - ScrumPulse',
      description: 'Practical articles on forecasting, cycle time, code reviews, Sprint Goals and metrics, with worked examples, diagrams and sources.',
      path: '/blog'
    });
  }
}
