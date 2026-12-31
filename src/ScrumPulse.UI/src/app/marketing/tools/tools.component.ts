import { Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { FooterComponent } from '../../core/components/footer/footer.component';
import { MarketingHeaderComponent } from '../marketing-header.component';
import { PageMetadataService } from '../page-metadata.service';

export const TOOLS = [
  {
    path: '/tools/sprint-forecast',
    name: 'Sprint forecast calculator',
    question: 'When will it be done?',
    text: 'Enter what your team finished in recent Sprints. A simulation shows when the rest will be done, and how sure you can be of each date.'
  },
  {
    path: '/tools/sprint-capacity',
    name: 'Sprint capacity calculator',
    question: 'How much can we take on?',
    text: 'From the number of people to the hours that are really left, after leave, public holidays, meetings and support.'
  },
  {
    path: '/tools/cycle-time-percentiles',
    name: 'Cycle time percentile calculator',
    question: 'How long does something take with us?',
    text: 'Paste the days your last items took and get a sentence you can stand behind: "85% of our items within nine days".'
  }
] as const;

@Component({
  selector: 'app-tools',
  imports: [RouterLink, MarketingHeaderComponent, FooterComponent],
  styleUrl: '../marketing.css',
  template: `
    <app-marketing-header />

    <main class="marketing-page">
      <h1>Free calculators for Scrum teams</h1>
      <p>
        Three questions come up in every team, and all three are usually answered by gut feeling. These calculators answer them with your own
        numbers. They are free, need no account, and run entirely in your browser: what you type never leaves your computer.
      </p>

      <div class="post-list">
        @for (tool of tools; track tool.path) {
          <a class="post-card" [routerLink]="tool.path">
            <h2>{{ tool.question }}</h2>
            <p>{{ tool.text }}</p>
            <div class="post-meta"><span class="topic-tag">{{ tool.name }}</span></div>
          </a>
        }
      </div>

      <h2>What you need</h2>
      <p>
        Hardly anything. For the forecast, the number of items finished in each of your last six to twelve Sprints. For the capacity, a look at
        the holiday calendar. For the percentiles, the start and end dates of about twenty finished items. If your team uses Azure DevOps, the
        <a routerLink="/blog/cycle-time-from-azure-devops">guide to cycle times</a> shows how to export them in a few minutes.
      </p>

      <h2>Why no estimates</h2>
      <p>
        None of the calculators asks for story points. They use what has really happened, because that already contains everything an estimate
        tends to forget: interruptions, waiting, holidays and optimism. You can read more about this in
        <a routerLink="/blog/what-story-points-measure">what story points really measure</a>.
      </p>
    </main>

    <app-footer />
  `
})
export class ToolsComponent {
  protected readonly tools = TOOLS;

  constructor() {
    inject(PageMetadataService).apply({
      title: 'Free calculators for Scrum teams - ScrumPulse',
      description: 'When will it be done, how much can we take on, and how long do things take? Three free calculators that use your own numbers and run in your browser.',
      path: '/tools'
    });
  }
}
