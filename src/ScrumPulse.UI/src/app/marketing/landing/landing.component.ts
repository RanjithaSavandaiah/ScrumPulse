import { Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { FooterComponent } from '../../core/components/footer/footer.component';
import { findPostBySlug } from '../blog/blog-posts.data';
import { MarketingHeaderComponent } from '../marketing-header.component';
import { TOOLS } from '../tools/tools.component';
import { PageMetadataService } from '../page-metadata.service';
import { DemoModeService } from '../../demo/demo-mode.service';

@Component({
  selector: 'app-landing',
  imports: [RouterLink, MarketingHeaderComponent, FooterComponent],
  styleUrl: '../marketing.css',
  template: `
    <app-marketing-header />

    <main class="marketing-page wide">
      <section class="hero">
        <h1>See where your sprint is actually losing time</h1>
        <p class="tagline">
          ScrumPulse tracks the things a burndown chart hides: how long code waits for review,
          how long blockers sit unresolved, and how much capacity leave has quietly removed.
          Free for teams that want evidence rather than a feeling.
        </p>

        <div class="hero-actions">
          <a class="cta cta-primary" routerLink="/app" (click)="launchDashboard()">Open the app &rarr;</a>
          <a class="cta cta-secondary" routerLink="/demo">Try it with sample data</a>
          <a class="cta cta-secondary" routerLink="/blog">Read the articles</a>
        </div>
      </section>

      <h2>Start with an idea</h2>
      <p>
        You do not need the app to get something out of this site. These articles each explain one idea that changes how a team works, with an
        example you can check and the sources behind it.
      </p>
      <div class="feature-grid">
        @for (post of featured; track post.slug) {
          <a class="feature-card" [routerLink]="['/blog', post.slug]">
            <h3>{{ post.title }}</h3>
            <p>{{ post.summary }}</p>
          </a>
        }
      </div>
      <p><a routerLink="/blog">All articles</a>, and a <a routerLink="/glossary">glossary</a> for the terms.</p>

      <h2>Answer three questions with your own numbers</h2>
      <div class="feature-grid">
        @for (tool of tools; track tool.path) {
          <a class="feature-card" [routerLink]="tool.path">
            <h3>{{ tool.question }}</h3>
            <p>{{ tool.text }}</p>
          </a>
        }
      </div>

      <h2>What the app measures</h2>
      <p>
        Most delivery tooling tells you what is in progress. ScrumPulse is built around the
        question of where time goes between starting a piece of work and shipping it, because
        that gap is where predictability is won or lost.
      </p>

      <div class="feature-grid">
        <article class="feature-card">
          <h3>Cycle time by stage</h3>
          <p>
            Seven timestamps from backlog to done, so you can see whether work is slow to build
            or slow to be reviewed. They have different fixes.
          </p>
        </article>

        <article class="feature-card">
          <h3>Blockers</h3>
          <p>
            Every blocker carries a working-hours clock and a root cause. Escalation stops being
            a personal decision and becomes a threshold.
          </p>
        </article>

        <article class="feature-card">
          <h3>Capacity-adjusted velocity</h3>
          <p>
            Net focus hours after approved leave and working days, so a sprint with two people
            away is not compared against one at full strength.
          </p>
        </article>

        <article class="feature-card">
          <h3>Say-do predictability</h3>
          <p>
            Committed against delivered across sprints, presented as a forecast you can plan
            around rather than a score to defend.
          </p>
        </article>

        <article class="feature-card">
          <h3>Review turnaround</h3>
          <p>
            Pull request latency and the ratio of actionable to total comments, measured per
            item rather than per person.
          </p>
        </article>

        <article class="feature-card">
          <h3>A coach that shows its figures</h3>
          <p>
            Summaries of your Sprint in which every number is checked against your data, and
            stand-up updates written from what was said on the call.
          </p>
        </article>
      </div>

      <h2>Built around one opinion</h2>
      <p>
        A metric that cannot change a decision is decoration. Every number here is attached to
        something a scrum master can act on this sprint: a review window to introduce, a blocker
        to escalate, a commitment to adjust. Metrics that only produce a chart were deliberately
        left out.
      </p>
      <p>
        That extends to how the measurements are framed. Per-stage timings sit on the work item
        rather than the person, because the moment review latency becomes an individual's score,
        reviews get fast and stop being reviews.
      </p>

      <div class="hero-actions" style="justify-content: flex-start; margin-top: 2rem">
        <a class="cta cta-primary" routerLink="/app" (click)="launchDashboard()">Open the app &rarr;</a>
        <a class="cta cta-secondary" routerLink="/contact">Get in touch</a>
      </div>
    </main>

    <app-footer />
  `
})
export class LandingComponent {
  private readonly demoMode = inject(DemoModeService);

  protected readonly tools = TOOLS;
  protected readonly featured = [
    'why-busy-teams-are-slow', 'monte-carlo-forecasting', 'code-review-size-and-speed',
    'goodharts-law-engineering-metrics', 'percentiles-not-averages', 'what-story-points-measure'
  ].flatMap(slug => findPostBySlug(slug) ?? []);

  constructor() {
    inject(PageMetadataService).apply({
      title: 'ScrumPulse - see where your Sprint loses time',
      description:
        'Articles, free calculators and a tool that show Scrum teams where their time goes: reviews, blockers, capacity and forecasts.',
      path: '/'
    });
  }

  /** Ends demo mode. */
  protected launchDashboard(): void {
    this.demoMode.disable();
  }
}
