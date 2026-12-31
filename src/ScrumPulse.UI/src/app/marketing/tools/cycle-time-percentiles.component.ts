import { Component, computed, inject, signal } from '@angular/core';
import { FormField, form } from '@angular/forms/signals';
import { RouterLink } from '@angular/router';
import { FooterComponent } from '../../core/components/footer/footer.component';
import { MarketingHeaderComponent } from '../marketing-header.component';
import { PageMetadataService } from '../page-metadata.service';
import { parseNumbers, percentile } from './calculations';
import { FIELD_STATUS_CLASSES } from '../../core/forms/field-status';

@Component({
  selector: 'app-cycle-time-percentiles',
  providers: [FIELD_STATUS_CLASSES],
  imports: [FormField, RouterLink, MarketingHeaderComponent, FooterComponent],
  styleUrls: ['../marketing.css', './tools.css'],
  template: `
    <app-marketing-header />

    <main class="marketing-page">
      <a class="back-link" routerLink="/tools">← All calculators</a>
      <h1>Cycle time percentile calculator</h1>
      <p>
        Paste how many days your last items took. You get the average, the percentiles and a sentence your team can stand behind when
        somebody asks "how long will it take?"
      </p>

      <section class="tool-panel" aria-label="Calculator">
        <div class="tool-inputs">
          <label class="wide">
            Days from start to finish, one number per item
            <textarea rows="4" data-testid="durations" [formField]="textField"></textarea>
            <small>You can paste a column straight from Excel. Twenty to thirty items are a good start.</small>
          </label>
        </div>

        <div class="tool-result" role="status">
          @if (problem(); as message) {
            <p class="tool-problem">{{ message }}</p>
          } @else {
            <p class="tool-headline">
              "We finish <strong data-testid="expectation">85% of our items within {{ at(0.85) }} days</strong>."
            </p>
            <table>
              <caption>{{ durations().values.length }} items</caption>
              <thead><tr><th scope="col">Measure</th><th scope="col">Days</th><th scope="col">What it tells you</th></tr></thead>
              <tbody>
                <tr><td>50th percentile</td><td>{{ at(0.5) }}</td><td>At least half were this fast or faster</td></tr>
                <tr><td>Average</td><td data-testid="average">{{ average() }}</td><td>{{ withinAverage() }}% took no longer than this</td></tr>
                <tr><td>85th percentile</td><td>{{ at(0.85) }}</td><td>A promise you can usually keep</td></tr>
                <tr><td>95th percentile</td><td>{{ at(0.95) }}</td><td>Beyond this, something went wrong</td></tr>
              </tbody>
            </table>
            @if (durations().values.length < 20) {
              <p>With fewer than 20 items, a single slow one changes the result a lot. Treat it as a first impression.</p>
            }
          }
        </div>
      </section>

      <h2>Which date is the start?</h2>
      <p>
        Use the moment somebody began working on the item, not the moment it was written down. The end is when it met your Definition of Done.
        What matters most is that you use the same two moments for every item. If you use Azure DevOps,
        <a routerLink="/blog/cycle-time-from-azure-devops">this guide</a> shows how to export the numbers.
      </p>

      <h2>What to do with the result</h2>
      <ol>
        <li>Put the sentence on your team page. It answers most questions about dates before they are asked.</li>
        <li>Compare open items with it every day. An item older than the 85th percentile needs help today.</li>
        <li>Look at the three slowest items together and ask on which day you knew that something was wrong.</li>
        <li>Calculate it again every month. When the 85th percentile falls, you have really become more reliable.</li>
      </ol>

      <h2>Keep different work apart</h2>
      <p>
        Small text changes and large integrations do not belong in the same list. If your items differ a lot, calculate each kind separately
        as soon as you have about twenty of each.
      </p>

      <h2>Your data stays with you</h2>
      <p>The calculation runs in your browser. Nothing you type is sent to us or stored.</p>

      <p>
        Why averages mislead, with an example of twenty items:
        <a routerLink="/blog/percentiles-not-averages">Stop reporting the average</a>
      </p>
    </main>

    <app-footer />
  `
})
export class CycleTimePercentilesComponent {
  protected readonly text = signal('3, 1, 2, 5, 2, 19, 3, 4, 2, 9, 1, 3, 27, 2, 6, 4, 3, 12, 7, 5');
  protected readonly textField = form(this.text);
  protected readonly durations = computed(() => parseNumbers(this.text()));

  protected readonly problem = computed(() => {
    const { values, rejected } = this.durations();
    if (rejected.length > 0) return `This is not a number: ${rejected[0]}`;
    return values.length < 5 ? 'Enter at least five items.' : null;
  });

  private readonly exactAverage = computed(() => {
    const { values } = this.durations();
    return values.reduce((sum, value) => sum + value, 0) / values.length;
  });
  protected readonly average = computed(() => Math.round(this.exactAverage() * 10) / 10);
  protected readonly withinAverage = computed(() => {
    const { values } = this.durations();
    return Math.round((values.filter(value => value <= this.exactAverage()).length / values.length) * 100);
  });

  constructor() {
    inject(PageMetadataService).apply({
      title: 'Cycle time percentile calculator - ScrumPulse',
      description: 'Free calculator: paste how many days your items took and get the average, the 50th, 85th and 95th percentile and a sentence for your team page.',
      path: '/tools/cycle-time-percentiles'
    });
  }

  protected at(share: number): number {
    return percentile(this.durations().values, share);
  }
}
